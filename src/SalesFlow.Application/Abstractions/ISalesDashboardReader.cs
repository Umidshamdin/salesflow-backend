using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Abstractions;

public sealed record StageCurrencyMetric(DealStage Stage, string Currency, int Count, decimal Amount);

public sealed record CurrencySummary(string Currency, decimal OpenPipeline, decimal WeightedForecast, decimal WonRevenue);

public sealed record MonthlySalesMetric(int Year, int Month, string Currency, int WonDeals, int LostDeals, decimal WonRevenue, decimal LostRevenue, decimal? WinRatePercent)
{
    public decimal ReceivedPayments { get; init; }
}

public sealed record PeriodCurrencyMetric(string Currency, int WonDeals, int LostDeals, decimal WonRevenue, decimal LostRevenue, decimal ReceivedPayments, decimal PreviousWonRevenue, decimal PreviousReceivedPayments, decimal? RevenueChangePercent, decimal? PaymentChangePercent);

public sealed record ReceivableMetric(string Currency, int OutstandingInvoices, int OverdueInvoices, decimal OutstandingAmount, decimal OverdueAmount);

public sealed record TopCustomerMetric(Guid CustomerId, string Name, string Currency, int WonDeals, decimal Revenue);

public sealed record TopProductMetric(Guid ProductId, string Name, string Sku, string Currency, decimal Quantity, decimal NetAmount, decimal TotalAmount);

public sealed record MonthlyGoalMetric(int Year, int Month, string Currency, decimal TargetAmount, decimal ActualAmount, decimal RemainingAmount, decimal? CompletionPercent);

public sealed record SalesDashboardDto(
    int TotalCustomers,
    int TotalLeads,
    int OpenTasks,
    int OverdueTasks,
    int TotalDeals,
    int WonDeals,
    int LostDeals,
    int OverdueInvoices,
    decimal ClosedWinRatePercent,
    IReadOnlyList<StageCurrencyMetric> ByStage,
    IReadOnlyList<CurrencySummary> ByCurrency)
{
    public DateTime? MonthlyFromUtc { get; init; }
    public DateTime? MonthlyToUtc { get; init; }

    public DateOnly PeriodFrom { get; init; }
    public DateOnly PeriodTo { get; init; }
    public DateOnly PreviousPeriodFrom { get; init; }
    public DateOnly PreviousPeriodTo { get; init; }

    public IReadOnlyList<MonthlySalesMetric> MonthlySales { get; init; } = Array.Empty<MonthlySalesMetric>();
    public IReadOnlyList<PeriodCurrencyMetric> PeriodByCurrency { get; init; } = Array.Empty<PeriodCurrencyMetric>();
    public IReadOnlyList<ReceivableMetric> Receivables { get; init; } = Array.Empty<ReceivableMetric>();
    public IReadOnlyList<TopCustomerMetric> TopCustomers { get; init; } = Array.Empty<TopCustomerMetric>();
    public IReadOnlyList<TopProductMetric> TopProducts { get; init; } = Array.Empty<TopProductMetric>();
    public IReadOnlyList<MonthlyGoalMetric> MonthlyGoals { get; init; } = Array.Empty<MonthlyGoalMetric>();
}

public interface ISalesDashboardReader
{
    Task<SalesDashboardDto> ReadAsync(Guid tenantId, CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null);
}