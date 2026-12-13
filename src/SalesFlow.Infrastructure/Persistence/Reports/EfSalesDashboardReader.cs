using Microsoft.EntityFrameworkCore;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Infrastructure.Persistence.Reports;

public sealed class EfSalesDashboardReader : ISalesDashboardReader
{
    private readonly SalesFlowDbContext _db;

    public EfSalesDashboardReader(SalesFlowDbContext db) => _db = db;

    public async Task<SalesDashboardDto> ReadAsync(Guid tenantId, CancellationToken ct, DateOnly? from = null, DateOnly? to = null)
    {
        if (_db.CurrentTenantId != tenantId || tenantId == Guid.Empty) throw new ForbiddenException("Tenant mismatch.");

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);

        if (from.HasValue != to.HasValue) throw new ValidationException("Both start and end dates are required.");

        var periodFrom = from ?? currentMonth;
        var periodTo = to ?? today;

        if (periodFrom.Year < 2000) throw new ValidationException("Invalid start date.");
        if (periodFrom > periodTo) throw new ValidationException("Start date cannot be greater than end date.");
        if (periodTo > today) throw new ValidationException("End date cannot be in the future.");

        var periodDays = periodTo.DayNumber - periodFrom.DayNumber + 1;

        if (periodDays > 366) throw new ValidationException("The reporting period cannot exceed 366 days.");

        var previousFrom = periodFrom.AddDays(-periodDays);
        var previousTo = periodFrom.AddDays(-1);

        var periodStart = StartOfDay(periodFrom);
        var periodEnd = periodTo == today ? now : StartOfDay(periodTo.AddDays(1));
        var previousStart = StartOfDay(previousFrom);

        var monthlyFrom = currentMonth.AddMonths(-11);
        var monthlyStart = StartOfDay(monthlyFrom);

        var customerQuery = _db.Customers.AsNoTracking().Where(x => x.TenantId == tenantId);
        var leadQuery = _db.Leads.AsNoTracking().Where(x => x.TenantId == tenantId);
        var taskQuery = _db.SalesTasks.AsNoTracking().Where(x => x.TenantId == tenantId);
        var dealQuery = _db.Deals.AsNoTracking().Where(x => x.TenantId == tenantId);
        var invoiceQuery = _db.SalesInvoices.AsNoTracking().Where(x => x.TenantId == tenantId);
        var paymentQuery = _db.SalesPayments.AsNoTracking().Where(x => x.TenantId == tenantId);
        var goalQuery = _db.SalesGoals.AsNoTracking().Where(x => x.TenantId == tenantId);
        var orderQuery = _db.SalesOrders.AsNoTracking().Where(x => x.TenantId == tenantId);
        var quoteLineQuery = _db.SalesQuoteLines.AsNoTracking().Where(x => x.TenantId == tenantId);
        var productQuery = _db.Products.AsNoTracking().Where(x => x.TenantId == tenantId);

        var customers = await customerQuery.CountAsync(x => x.IsActive, ct);
        var leads = await leadQuery.CountAsync(ct);
        var tasks = await taskQuery.CountAsync(x => x.Status == SalesTaskStatus.Open, ct);
        var overdueTasks = await taskQuery.CountAsync(x => x.Status == SalesTaskStatus.Open && x.DueAt != null && x.DueAt < now, ct);

        var outstandingInvoices = invoiceQuery.Where(x => x.Status == InvoiceStatus.Issued && x.TotalAmount > x.PaidAmount);
        var overdueInvoices = await outstandingInvoices.CountAsync(x => x.DueDate < today, ct);

        var deals = await dealQuery
            .GroupBy(x => new { x.Stage, x.Currency })
            .Select(g => new StageCurrencyMetric(g.Key.Stage, g.Key.Currency, g.Count(), g.Sum(x => x.Amount)))
            .ToListAsync(ct);

        var won = deals.Where(x => x.Stage == DealStage.Won).Sum(x => x.Count);
        var lost = deals.Where(x => x.Stage == DealStage.Lost).Sum(x => x.Count);
        var total = deals.Sum(x => x.Count);
        var winRate = CalculateWinRate(won, lost) ?? 0m;

        var forecastRows = await dealQuery.Where(x => x.Stage != DealStage.Won && x.Stage != DealStage.Lost).GroupBy(x => new { x.Currency, x.Stage, x.ProbabilityPercent }).Select(g => new { g.Key.Currency, g.Key.Stage, g.Key.ProbabilityPercent, Amount = g.Sum(x => x.Amount) }).ToListAsync(ct);
        var summaries = deals.GroupBy(x => x.Currency)
            .Select(g => new CurrencySummary(
                g.Key,
                g.Where(x => x.Stage is not DealStage.Won and not DealStage.Lost).Sum(x => x.Amount),
                Round(forecastRows.Where(x => x.Currency == g.Key).Sum(x => x.Amount * (x.ProbabilityPercent.HasValue ? x.ProbabilityPercent.Value / 100m : Probability(x.Stage)))),
                g.Where(x => x.Stage == DealStage.Won).Sum(x => x.Amount)))
            .OrderBy(x => x.Currency)
            .ToArray();

        var closedDeals = dealQuery.Where(x => x.ClosedAt.HasValue && (x.Stage == DealStage.Won || x.Stage == DealStage.Lost));

        var payments = from payment in paymentQuery
                       join invoice in invoiceQuery on payment.InvoiceId equals invoice.Id
                       select new { payment.RecordedAt, payment.Amount, invoice.Currency };

        var monthlyDealRows = await closedDeals
            .Where(x => x.ClosedAt!.Value >= monthlyStart && x.ClosedAt.Value < now)
            .GroupBy(x => new { Year = x.ClosedAt!.Value.Year, Month = x.ClosedAt.Value.Month, x.Currency, x.Stage })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Currency, g.Key.Stage, Count = g.Count(), Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        var monthlyPaymentRows = await payments
            .Where(x => x.RecordedAt >= monthlyStart && x.RecordedAt < now)
            .GroupBy(x => new { x.RecordedAt.Year, x.RecordedAt.Month, x.Currency })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Currency, Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        var periodDealRows = await closedDeals
            .Where(x => x.ClosedAt!.Value >= previousStart && x.ClosedAt.Value < periodEnd)
            .GroupBy(x => new { x.Currency, x.Stage, IsCurrent = x.ClosedAt!.Value >= periodStart })
            .Select(g => new { g.Key.Currency, g.Key.Stage, g.Key.IsCurrent, Count = g.Count(), Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        var periodPaymentRows = await payments
            .Where(x => x.RecordedAt >= previousStart && x.RecordedAt < periodEnd)
            .GroupBy(x => new { x.Currency, IsCurrent = x.RecordedAt >= periodStart })
            .Select(g => new { g.Key.Currency, g.Key.IsCurrent, Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        var receivables = await outstandingInvoices
            .GroupBy(x => x.Currency)
            .Select(g => new ReceivableMetric(
                g.Key,
                g.Count(),
                g.Count(x => x.DueDate < today),
                g.Sum(x => x.TotalAmount - x.PaidAmount),
                g.Sum(x => x.DueDate < today ? x.TotalAmount - x.PaidAmount : 0m)))
            .ToListAsync(ct);

        var goalRows = await goalQuery
            .Where(x => x.Year == today.Year && x.Month == today.Month)
            .GroupBy(x => x.Currency)
            .Select(g => new { Currency = g.Key, TargetAmount = g.Sum(x => x.TargetAmount) })
            .ToListAsync(ct);

        var fulfilledOrders = orderQuery.Where(x => x.Status == SalesOrderStatus.Fulfilled && x.UpdatedAt.HasValue && x.UpdatedAt.Value >= periodStart && x.UpdatedAt.Value < periodEnd);

        var orderCurrencies = await fulfilledOrders.Select(x => x.Currency).Distinct().ToListAsync(ct);

        var currencies = summaries.Select(x => x.Currency)
            .Concat(monthlyDealRows.Select(x => x.Currency))
            .Concat(monthlyPaymentRows.Select(x => x.Currency))
            .Concat(periodDealRows.Select(x => x.Currency))
            .Concat(periodPaymentRows.Select(x => x.Currency))
            .Concat(receivables.Select(x => x.Currency))
            .Concat(goalRows.Select(x => x.Currency))
            .Concat(orderCurrencies)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x)
            .ToArray();

        var monthlyDealLookup = monthlyDealRows.ToDictionary(x => (x.Year, x.Month, x.Currency, x.Stage));
        var monthlyPaymentLookup = monthlyPaymentRows.ToDictionary(x => (x.Year, x.Month, x.Currency));

        var monthlySales = new List<MonthlySalesMetric>();

        for (var i = 0; i < 12; i++)
        {
            var month = monthlyFrom.AddMonths(i);

            foreach (var currency in currencies)
            {
                monthlyDealLookup.TryGetValue((month.Year, month.Month, currency, DealStage.Won), out var wonMonth);
                monthlyDealLookup.TryGetValue((month.Year, month.Month, currency, DealStage.Lost), out var lostMonth);
                monthlyPaymentLookup.TryGetValue((month.Year, month.Month, currency), out var paymentMonth);

                var wonCount = wonMonth?.Count ?? 0;
                var lostCount = lostMonth?.Count ?? 0;

                monthlySales.Add(new MonthlySalesMetric(month.Year, month.Month, currency, wonCount, lostCount, wonMonth?.Amount ?? 0m, lostMonth?.Amount ?? 0m, CalculateWinRate(wonCount, lostCount))
                {
                    ReceivedPayments = paymentMonth?.Amount ?? 0m
                });
            }
        }

        var periodMetrics = new List<PeriodCurrencyMetric>();

        foreach (var currency in currencies)
        {
            var currentWon = periodDealRows.FirstOrDefault(x => x.Currency == currency && x.Stage == DealStage.Won && x.IsCurrent);
            var currentLost = periodDealRows.FirstOrDefault(x => x.Currency == currency && x.Stage == DealStage.Lost && x.IsCurrent);
            var previousWon = periodDealRows.FirstOrDefault(x => x.Currency == currency && x.Stage == DealStage.Won && !x.IsCurrent);

            var currentPayment = periodPaymentRows.FirstOrDefault(x => x.Currency == currency && x.IsCurrent)?.Amount ?? 0m;
            var previousPayment = periodPaymentRows.FirstOrDefault(x => x.Currency == currency && !x.IsCurrent)?.Amount ?? 0m;

            var currentRevenue = currentWon?.Amount ?? 0m;
            var previousRevenue = previousWon?.Amount ?? 0m;

            periodMetrics.Add(new PeriodCurrencyMetric(
                currency,
                currentWon?.Count ?? 0,
                currentLost?.Count ?? 0,
                currentRevenue,
                currentLost?.Amount ?? 0m,
                currentPayment,
                previousRevenue,
                previousPayment,
                CalculateChange(currentRevenue, previousRevenue),
                CalculateChange(currentPayment, previousPayment)));
        }

        var topCustomers = new List<TopCustomerMetric>();

        var periodWonDeals = closedDeals.Where(x => x.Stage == DealStage.Won && x.ClosedAt!.Value >= periodStart && x.ClosedAt.Value < periodEnd);

        foreach (var currency in currencies)
        {
            var customerRows = await (
                from deal in periodWonDeals
                join customer in customerQuery on deal.CustomerId equals customer.Id
                where deal.Currency == currency
                group deal by new { customer.Id, customer.Name, deal.Currency } into g
                orderby g.Sum(x => x.Amount) descending, g.Key.Id
                select new TopCustomerMetric(g.Key.Id, g.Key.Name, g.Key.Currency, g.Count(), g.Sum(x => x.Amount)))
                .Take(5)
                .ToListAsync(ct);

            topCustomers.AddRange(customerRows);
        }

        var topProducts = new List<TopProductMetric>();

        foreach (var currency in orderCurrencies)
        {
            var productRows = await (
                from order in fulfilledOrders
                join line in quoteLineQuery on order.QuoteId equals line.QuoteId
                join product in productQuery on line.ProductId equals product.Id
                where order.Currency == currency
                group line by new { product.Id, product.Name, product.Sku, order.Currency } into g
                orderby g.Sum(x => x.Quantity) descending, g.Key.Id
                select new TopProductMetric(
                    g.Key.Id,
                    g.Key.Name,
                    g.Key.Sku,
                    g.Key.Currency,
                    g.Sum(x => x.Quantity),
                    g.Sum(x => x.NetAmount),
                    g.Sum(x => x.NetAmount + x.TaxAmount)))
                .Take(5)
                .ToListAsync(ct);

            topProducts.AddRange(productRows);
        }

        var monthlyGoals = goalRows.Select(goal =>
        {
            var actual = monthlySales.FirstOrDefault(x => x.Year == today.Year && x.Month == today.Month && x.Currency == goal.Currency)?.WonRevenue ?? 0m;
            var remaining = Math.Max(0m, goal.TargetAmount - actual);
            decimal? completion = goal.TargetAmount > 0m ? Round(actual / goal.TargetAmount * 100m) : null;

            return new MonthlyGoalMetric(today.Year, today.Month, goal.Currency, goal.TargetAmount, actual, remaining, completion);
        }).ToArray();

        return new SalesDashboardDto(customers, leads, tasks, overdueTasks, total, won, lost, overdueInvoices, winRate, deals, summaries)
        {
            MonthlyFromUtc = monthlyStart.ToUniversalTime(),
            MonthlyToUtc = now.ToUniversalTime(),
            PeriodFrom = periodFrom,
            PeriodTo = periodTo,
            PreviousPeriodFrom = previousFrom,
            PreviousPeriodTo = previousTo,
            MonthlySales = monthlySales,
            PeriodByCurrency = periodMetrics,
            Receivables = receivables,
            TopCustomers = topCustomers,
            TopProducts = topProducts,
            MonthlyGoals = monthlyGoals
        };
    }

    private static DateTime StartOfDay(DateOnly date) => date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal? CalculateWinRate(int won, int lost) => won + lost == 0 ? null : Round(100m * won / (won + lost));

    private static decimal? CalculateChange(decimal current, decimal previous) => previous == 0m ? null : Round((current - previous) / previous * 100m);

    private static decimal Probability(DealStage stage) => stage switch
    {
        DealStage.Prospecting => 0.10m,
        DealStage.Qualification => 0.25m,
        DealStage.Proposal => 0.50m,
        DealStage.Negotiation => 0.75m,
        _ => 0m
    };
}