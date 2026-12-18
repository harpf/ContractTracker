using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Contracts;

internal static class ChangeLogWriter
{
    public const string ContractTarget = "Vertrag";

    public static async Task WriteAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid contractId,
        string nowUtc,
        string action,
        string? field,
        string? oldValue,
        string? newValue,
        string computerName,
        string? reason,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO change_log(
                target_type, target_id, timestamp_utc, action, field, old_value, new_value, computer_name, reason)
            VALUES ($targetType, $targetId, $now, $action, $field, $old, $new, $computer, $reason);
            """;
        command.Parameters.AddWithValue("$targetType", ContractTarget);
        command.Parameters.AddWithValue("$targetId", contractId.ToString("D"));
        command.Parameters.AddWithValue("$now", nowUtc);
        command.Parameters.AddWithValue("$action", action);
        command.Parameters.AddWithValue("$field", Value(field));
        command.Parameters.AddWithValue("$old", Value(oldValue));
        command.Parameters.AddWithValue("$new", Value(newValue));
        command.Parameters.AddWithValue("$computer", computerName);
        command.Parameters.AddWithValue("$reason", Value(reason));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static object Value(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();
}
