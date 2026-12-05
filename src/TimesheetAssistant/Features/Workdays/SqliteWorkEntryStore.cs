using System.Globalization;
using Microsoft.Data.Sqlite;
using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.Features.Workdays;

public sealed class SqliteWorkEntryStore : IWorkEntryStore, IOutstandingDaysStore, ITransferStatusStore, IDisposable
{
    private const int BusyTimeoutSeconds = 5;
    private const string Columns = "entry_id, work_date, jira_id, title, description, duration_minutes, creation_order";
    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    internal SqliteWorkEntryStore(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            DefaultTimeout = BusyTimeoutSeconds
        }.ToString();
    }

    internal void Initialize(bool isNew)
    {
        if (!isNew)
        {
            // Inspect existing files read-only before any schema/transaction writes.
            var inspection = new SqliteConnectionStringBuilder(_connectionString)
            {
                Mode = SqliteOpenMode.ReadOnly
            };
            using var existing = new SqliteConnection(inspection.ToString());
            existing.Open();
            using var version = existing.CreateCommand();
            version.CommandText = "PRAGMA user_version;";

            var schemaVersion = Convert.ToInt64(version.ExecuteScalar(), CultureInfo.InvariantCulture);

            if (schemaVersion == 1)
            {
                throw new StorageInitializationException(
                    "This database is from a previous version. Your data has not been changed. To start over, close the application, move or delete timesheet.db from the data directory, and restart the application.");
            }

            if (schemaVersion is not (2 or 3))
            {
                throw new StorageInitializationException(
                    "This database version is not supported. Your data has not been replaced. Use a compatible application version.");
            }

            using var integrity = existing.CreateCommand();
            integrity.CommandText = "PRAGMA quick_check;";

            if (!string.Equals(integrity.ExecuteScalar() as string, "ok", StringComparison.Ordinal))
            {
                throw new StorageInitializationException("The database is damaged. Your data has not been replaced.");
            }

            using var schema = existing.CreateCommand();
            schema.CommandText = $"SELECT {Columns} FROM work_entries LIMIT 0;";
            using var reader = schema.ExecuteReader();
            using var stateSchema = existing.CreateCommand();
            stateSchema.CommandText = "SELECT outstanding_tracking.start_date FROM outstanding_tracking LIMIT 0;";
            using var stateReader = stateSchema.ExecuteReader();
            stateReader.Dispose();
            reader.Dispose();
            existing.Close();
            using var writable = OpenConnection();

            if (schemaVersion == 2)
            {
                using var migration = writable.BeginTransaction();
                using var migrate = writable.CreateCommand();
                migrate.Transaction = migration;
                migrate.CommandText = """
                    CREATE TABLE transfer_status (work_date TEXT PRIMARY KEY NOT NULL, jira INTEGER NOT NULL CHECK(jira IN (0, 1)), mywork INTEGER NOT NULL CHECK(mywork IN (0, 1))) STRICT;
                    PRAGMA user_version = 3;
                    """;
                migrate.ExecuteNonQuery();
                migration.Commit();
            }
            else
            {
                using var transfers = writable.CreateCommand();
                transfers.CommandText = "SELECT work_date, jira, mywork FROM transfer_status LIMIT 0;";
                using var transferReader = transfers.ExecuteReader();
            }

            return;
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE work_entries (
                creation_order INTEGER PRIMARY KEY AUTOINCREMENT,
                entry_id TEXT NOT NULL UNIQUE,
                work_date TEXT NOT NULL CHECK(length(work_date) = 10 AND work_date GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'),
                jira_id TEXT NOT NULL CHECK(length(trim(jira_id)) > 0 AND jira_id = trim(jira_id)),
                title TEXT NOT NULL CHECK(length(trim(title)) > 0 AND title = trim(title)),
                description TEXT NOT NULL DEFAULT '',
                duration_minutes INTEGER NOT NULL CHECK(duration_minutes BETWEEN 1 AND 1440)
            ) STRICT;
            CREATE INDEX work_entries_date_order ON work_entries(work_date, creation_order);
            CREATE TABLE outstanding_tracking (id INTEGER PRIMARY KEY CHECK(id = 1), start_date TEXT NOT NULL) STRICT;
            CREATE TABLE transfer_status (work_date TEXT PRIMARY KEY NOT NULL, jira INTEGER NOT NULL CHECK(jira IN (0, 1)), mywork INTEGER NOT NULL CHECK(mywork IN (0, 1))) STRICT;
            PRAGMA user_version = 3;
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public Task<OutstandingDaysState> ReadStateAsync(DateOnly initialStart, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var initialize = connection.CreateCommand();
            initialize.Transaction = transaction;
            initialize.CommandText = "INSERT OR IGNORE INTO outstanding_tracking(id, start_date) SELECT 1, MIN($start, COALESCE(MIN(work_date), $start)) FROM work_entries;";
            initialize.Parameters.AddWithValue("$start", FormatDate(initialStart));
            initialize.ExecuteNonQuery();
            using var read = connection.CreateCommand();
            read.Transaction = transaction;
            read.CommandText = "SELECT start_date FROM outstanding_tracking WHERE id = 1;";
            var start = DateOnly.ParseExact((string)read.ExecuteScalar()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            transaction.Commit();

            return new OutstandingDaysState(start);
        }, cancellationToken);

    private static void EntryChanged(SqliteConnection connection, SqliteTransaction transaction, DateOnly date)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE outstanding_tracking SET start_date = MIN(start_date, $date) WHERE id = 1;";
        command.Parameters.AddWithValue("$date", FormatDate(date));
        command.ExecuteNonQuery();
        using var reset = connection.CreateCommand();
        reset.Transaction = transaction;
        reset.CommandText = "DELETE FROM transfer_status WHERE work_date = $date;";
        reset.Parameters.AddWithValue("$date", FormatDate(date));
        reset.ExecuteNonQuery();
    }

    public Task<IReadOnlyDictionary<DateOnly, TransferStatus>> ReadTransfersAsync(DateOnly fromInclusive,
        DateOnly beforeExclusive, CancellationToken cancellationToken = default) =>
        ExecuteAsync<IReadOnlyDictionary<DateOnly, TransferStatus>>(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT work_date, jira, mywork FROM transfer_status WHERE work_date >= $from AND work_date < $before;";
            command.Parameters.AddWithValue("$from", FormatDate(fromInclusive));
            command.Parameters.AddWithValue("$before", FormatDate(beforeExclusive));
            using var reader = command.ExecuteReader();
            var result = new Dictionary<DateOnly, TransferStatus>();

            while (reader.Read())
            {
                result.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    new TransferStatus(reader.GetInt64(1) != 0, reader.GetInt64(2) != 0));
            }

            return result;
        }, cancellationToken);

    public Task<bool> SetTransferAsync(DateOnly date, TransferSystem system, bool confirmed,
        CancellationToken cancellationToken = default) => ExecuteAsync(connection =>
    {
        if (system is not (TransferSystem.Jira or TransferSystem.MyWork))
        {
            throw new ArgumentOutOfRangeException(nameof(system));
        }

        using var transaction = connection.BeginTransaction();
        if (confirmed)
        {
            using var total = connection.CreateCommand();
            total.Transaction = transaction;
            total.CommandText = "SELECT COALESCE(SUM(duration_minutes), 0) FROM work_entries WHERE work_date = $date;";
            total.Parameters.AddWithValue("$date", FormatDate(date));
            if (Convert.ToInt64(total.ExecuteScalar(), CultureInfo.InvariantCulture) != WorkdayTotals.TargetMinutes)
            {
                return false;
            }
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var column = system == TransferSystem.Jira ? "jira" : "mywork";
        command.CommandText = $"INSERT INTO transfer_status(work_date, jira, mywork) VALUES($date, 0, 0) ON CONFLICT(work_date) DO NOTHING; UPDATE transfer_status SET {column} = $confirmed WHERE work_date = $date;";
        command.Parameters.AddWithValue("$date", FormatDate(date));
        command.Parameters.AddWithValue("$confirmed", confirmed ? 1 : 0);
        command.ExecuteNonQuery();
        transaction.Commit();

        return true;
    }, cancellationToken);

    public Task<IReadOnlyList<WorkEntry>> ReadAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        ExecuteAsync<IReadOnlyList<WorkEntry>>(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT {Columns} FROM work_entries WHERE work_date = $date ORDER BY creation_order;";
            command.Parameters.AddWithValue("$date", FormatDate(date));
            using var reader = command.ExecuteReader();
            var entries = new List<WorkEntry>();

            while (reader.Read())
            {
                entries.Add(ReadEntry(reader));
            }

            return entries.AsReadOnly();
        }, cancellationToken);

    public Task<WorkEntryHistoryPage> ReadHistoryAsync(DateOnly beforeExclusive, int dayLimit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dayLimit);

        return ReadHistoryPageAsync(null, beforeExclusive, dayLimit, cancellationToken);
    }

    public Task<WorkEntryHistoryPage> ReadHistoryRangeAsync(DateOnly fromInclusive, DateOnly beforeExclusive,
        CancellationToken cancellationToken = default)
    {
        if (fromInclusive >= beforeExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(fromInclusive));
        }

        return ReadHistoryPageAsync(fromInclusive, beforeExclusive, null, cancellationToken);
    }

    private Task<WorkEntryHistoryPage> ReadHistoryPageAsync(DateOnly? fromInclusive, DateOnly beforeExclusive,
        int? dayLimit, CancellationToken cancellationToken) =>
        ExecuteAsync(connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            var dates = new List<DateOnly>();

            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = fromInclusive.HasValue
                    ? "SELECT DISTINCT work_date FROM work_entries WHERE work_date >= $from AND work_date < $before ORDER BY work_date DESC;"
                    : "SELECT DISTINCT work_date FROM work_entries WHERE work_date < $before ORDER BY work_date DESC LIMIT $limit;";
                command.Parameters.AddWithValue("$before", FormatDate(beforeExclusive));

                if (fromInclusive.HasValue)
                {
                    command.Parameters.AddWithValue("$from", FormatDate(fromInclusive.Value));
                }
                else
                {
                    command.Parameters.AddWithValue("$limit", (long)dayLimit!.Value + 1);
                }

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    dates.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
                }
            }

            var hasOlder = dayLimit.HasValue && dates.Count > dayLimit.Value;

            if (hasOlder)
            {
                dates.RemoveAt(dates.Count - 1);
            }

            if (fromInclusive.HasValue)
            {
                using var lookahead = connection.CreateCommand();
                lookahead.Transaction = transaction;
                lookahead.CommandText = "SELECT EXISTS(SELECT 1 FROM work_entries WHERE work_date < $from);";
                lookahead.Parameters.AddWithValue("$from", FormatDate(fromInclusive.Value));
                hasOlder = Convert.ToInt64(lookahead.ExecuteScalar(), CultureInfo.InvariantCulture) != 0;
            }

            var days = new List<WorkdaySnapshot>();

            foreach (var date in dates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"SELECT {Columns} FROM work_entries WHERE work_date = $date ORDER BY creation_order;";
                command.Parameters.AddWithValue("$date", FormatDate(date));
                using var reader = command.ExecuteReader();
                var entries = new List<WorkEntry>();

                while (reader.Read())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    entries.Add(ReadEntry(reader));
                }

                days.Add(new WorkdaySnapshot(date, entries.AsReadOnly()));
            }

            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();

            return new WorkEntryHistoryPage(days, hasOlder);
        }, cancellationToken);

    public Task<WorkEntry> AddAsync(DateOnly date, WorkEntryValues values, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            var id = Guid.NewGuid();
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"""
                INSERT INTO work_entries(entry_id, work_date, jira_id, title, description, duration_minutes)
                VALUES($id, $date, $jira, $title, $description, $minutes)
                RETURNING {Columns};
                """;
            Bind(command, id, date, values);
            WorkEntry entry;

            using (var reader = command.ExecuteReader())
            {
                if (!reader.Read())
                {
                    throw new WorkEntryStoreException("The entry could not be saved.");
                }

                entry = ReadEntry(reader);
            }

            EntryChanged(connection, transaction, date);
            transaction.Commit();

            return entry;
        }, cancellationToken);

    public Task<WorkEntry?> UpdateAsync(Guid id, DateOnly date, WorkEntryValues values,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync<WorkEntry?>(connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"""
                UPDATE work_entries SET jira_id = $jira, title = $title,
                    description = $description, duration_minutes = $minutes
                WHERE entry_id = $id AND work_date = $date
                RETURNING {Columns};
                """;
            Bind(command, id, date, values);
            WorkEntry? entry;

            using (var reader = command.ExecuteReader())
            {
                entry = reader.Read() ? ReadEntry(reader) : null;

                if (reader.Read())
                {
                    throw new WorkEntryStoreException("The entry could not be updated safely.");
                }
            }

            if (entry is not null)
            {
                EntryChanged(connection, transaction, date);
            }

            transaction.Commit();

            return entry;
        }, cancellationToken);

    public Task<bool> DeleteAsync(Guid id, DateOnly date, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM work_entries WHERE entry_id = $id AND work_date = $date;";
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            command.Parameters.AddWithValue("$date", FormatDate(date));
            var affected = command.ExecuteNonQuery();

            if (affected is not (0 or 1))
            {
                throw new WorkEntryStoreException("The entry could not be deleted safely.");
            }

            if (affected == 1)
            {
                EntryChanged(connection, transaction, date);
            }

            transaction.Commit();

            return affected == 1;
        }, cancellationToken);

    private async Task<T> ExecuteAsync<T>(Func<SqliteConnection, T> operation, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            // Microsoft.Data.Sqlite performs synchronous I/O even through its async APIs.
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var connection = OpenConnection();

                // Once a mutation starts, return its committed result even if cancellation arrives.
                return operation(connection);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException
            or FormatException or OverflowException or InvalidCastException)
        {
            throw new WorkEntryStoreException("The local database operation failed.", exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);

        try
        {
            connection.Open();

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void Bind(SqliteCommand command, Guid id, DateOnly date, WorkEntryValues values)
    {
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$date", FormatDate(date));
        command.Parameters.AddWithValue("$jira", values.JiraId.Trim());
        command.Parameters.AddWithValue("$title", values.Title.Trim());
        command.Parameters.AddWithValue("$description", values.Description.Trim());
        command.Parameters.AddWithValue("$minutes", values.DurationMinutes);
    }

    private static WorkEntry ReadEntry(SqliteDataReader reader)
    {
        return new WorkEntry(Guid.ParseExact(reader.GetString(0), "D"),
            DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetInt32(5), reader.GetInt64(6));
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        _gate.Wait();

        try
        {
            _disposed = true;
        }
        finally
        {
            _gate.Release();
        }
    }
}
