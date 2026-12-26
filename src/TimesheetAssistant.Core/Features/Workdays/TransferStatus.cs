namespace TimesheetAssistant.Core.Features.Workdays;

public enum TransferSystem
{
    Jira,
    MyWork
}

public sealed record TransferStatus(bool Jira, bool? MyWork)
{
    public static TransferStatus Pending { get; } = new(false, false);

    public bool IsSettled => Jira && MyWork is not false;
}

public interface ITransferStatusStore
{
    Task<IReadOnlyDictionary<DateOnly, TransferStatus>> ReadTransfersAsync(DateOnly fromInclusive,
        DateOnly beforeExclusive, CancellationToken cancellationToken = default);

    Task<bool> SetTransferAsync(DateOnly date, TransferSystem system, bool confirmed,
        CancellationToken cancellationToken = default);
}
