using Splitwise.Internal.Json;
using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated expense DTOs to the public models.
/// </summary>
internal static class ExpenseMapper
{
    public static Expense ToModel(Dto.Expense dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("expense", "id"),
        GroupId = dto.Group_id,
        FriendshipId = dto.Friendship_id,
        ExpenseBundleId = dto.Expense_bundle_id,
        Description = dto.Description ?? "",
        Details = dto.Details,
        Cost = BalanceMapper.ToAmount(dto.Cost, "expense cost"),
        CurrencyCode = dto.Currency_code ?? "",
        Date = dto.Date,
        Payment = dto.Payment ?? false,
        TransactionConfirmed = dto.Transaction_confirmed ?? false,
        Category = dto.Category is { Id: { } categoryId } category
            ? new ExpenseCategory { Id = categoryId, Name = category.Name ?? "" }
            : null,
        Users = dto.Users?.Select(ToModel).ToList() ?? [],
        Repayments = dto.Repayments?.Select(r => new Repayment
        {
            From = r.From ?? throw MappingErrors.Missing("repayment", "from"),
            To = r.To ?? throw MappingErrors.Missing("repayment", "to"),
            Amount = BalanceMapper.ToAmount(r.Amount, "repayment"),
        }).ToList() ?? [],
        Repeats = dto.Repeats ?? false,
        RepeatInterval = ToRepeatInterval(dto.Repeat_interval),
        EmailReminder = dto.Email_reminder ?? false,
        EmailReminderInAdvance = dto.Email_reminder_in_advance,
        NextRepeat = SplitwiseFormat.TryParseDateTime(dto.Next_repeat),
        CommentsCount = dto.Comments_count ?? 0,
        Comments = dto.Comments?.Select(CommentMapper.ToModel).ToList() ?? [],
        Receipt = dto.Receipt is { } receipt
            ? new ExpenseReceipt { Large = UserMapper.ToUri(receipt.Large), Original = UserMapper.ToUri(receipt.Original) }
            : null,
        CreatedAt = dto.Created_at,
        CreatedBy = ToUser(dto.Created_by),
        UpdatedAt = dto.Updated_at,
        UpdatedBy = ToUser(dto.Updated_by),
        DeletedAt = dto.Deleted_at,
        DeletedBy = ToUser(dto.Deleted_by),
    };

    public static RepeatInterval ToRepeatInterval(string? value) => value switch
    {
        "never" => RepeatInterval.Never,
        "weekly" => RepeatInterval.Weekly,
        "fortnightly" => RepeatInterval.Fortnightly,
        "monthly" => RepeatInterval.Monthly,
        "yearly" => RepeatInterval.Yearly,
        _ => RepeatInterval.Unknown,
    };

    private static ExpenseShare ToModel(Dto.Share dto) => new()
    {
        UserId = dto.User_id ?? dto.User?.Id ?? throw MappingErrors.Missing("expense share", "user_id"),
        User = dto.User is { Id: { } userId } user
            ? new CommentUser
            {
                Id = userId,
                FirstName = user.First_name ?? "",
                LastName = user.Last_name,
                Picture = UserMapper.ToUri(user.Picture?.Medium),
            }
            : null,
        PaidShare = BalanceMapper.ToAmount(dto.Paid_share, "expense share"),
        OwedShare = BalanceMapper.ToAmount(dto.Owed_share, "expense share"),
        NetBalance = BalanceMapper.ToAmount(dto.Net_balance, "expense share"),
    };

    // Splitwise sends null, or a user without details, when nobody is recorded.
    private static User? ToUser(Dto.User? dto) => dto is { Id: not null } ? UserMapper.ToModel(dto) : null;
}
