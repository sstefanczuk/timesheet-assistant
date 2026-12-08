using System.Globalization;
using Microsoft.Data.Sqlite;
using TimesheetAssistant.Core.Features.EntryTemplates;
using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.Features.Workdays;

public sealed class SqliteWorkEntryStore : IWorkdayStore, IOutstandingDaysStore, ITransferStatusStore,
    IEntryTemplateStore, IDisposable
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

            if (schemaVersion is not (2 or 3 or 4 or 5))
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
                using (var migrate = writable.CreateCommand())
                {
                    migrate.Transaction = migration;
                    migrate.CommandText = "CREATE TABLE transfer_status (work_date TEXT PRIMARY KEY NOT NULL, jira INTEGER NOT NULL CHECK(jira IN (0, 1)), mywork INTEGER NOT NULL CHECK(mywork IN (0, 1))) STRICT;";
                    migrate.ExecuteNonQuery();
                }

                CreateOutOfOfficeTables(writable, migration);
                CreateEntryTemplateTable(writable, migration);
                SetSchemaVersion(writable, migration, 5);
                migration.Commit();
            }
            else if (schemaVersion == 3)
            {
                using var transfers = writable.CreateCommand();
                transfers.CommandText = "SELECT work_date, jira, mywork FROM transfer_status LIMIT 0;";
                using var transferReader = transfers.ExecuteReader();
                using var migration = writable.BeginTransaction();
                CreateOutOfOfficeTables(writable, migration);
                CreateEntryTemplateTable(writable, migration);
                SetSchemaVersion(writable, migration, 5);
                migration.Commit();
            }
            else if (schemaVersion == 4)
            {
                foreach (var statement in new[]
                {
                    "SELECT id, work_item_id FROM out_of_office_selection LIMIT 0;",
                    "SELECT work_item_id, jira_id, title FROM jira_work_items LIMIT 0;",
                    "SELECT work_date, day_type FROM workdays LIMIT 0;"
                })
                {
                    using var settings = writable.CreateCommand();
                    settings.CommandText = statement;
                    using var settingsReader = settings.ExecuteReader();
                }

                using var migration = writable.BeginTransaction();
                CreateEntryTemplateTable(writable, migration);
                SetSchemaVersion(writable, migration, 5);
                migration.Commit();
            }
            else
            {
                foreach (var statement in new[]
                {
                    "SELECT template_id, name, name_key, jira_id, title, description, duration_minutes FROM entry_templates LIMIT 0;",
                    "SELECT id, work_item_id FROM out_of_office_selection LIMIT 0;",
                    "SELECT work_item_id, jira_id, title FROM jira_work_items LIMIT 0;",
                    "SELECT work_date, day_type FROM workdays LIMIT 0;"
                })
                {
                    using var settings = writable.CreateCommand();
                    settings.CommandText = statement;
                    using var settingsReader = settings.ExecuteReader();
                }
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
            """;
        command.ExecuteNonQuery();
        CreateOutOfOfficeTables(connection, transaction);
        CreateEntryTemplateTable(connection, transaction);
        SetSchemaVersion(connection, transaction, 5);
        transaction.Commit();
    }

    private static void CreateEntryTemplateTable(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE entry_templates (
                template_id TEXT PRIMARY KEY NOT NULL,
                name TEXT NOT NULL CHECK(length(trim(name)) > 0 AND name = trim(name)),
                name_key TEXT NOT NULL COLLATE BINARY UNIQUE,
                jira_id TEXT NOT NULL CHECK(length(trim(jira_id)) > 0 AND jira_id = trim(jira_id)),
                title TEXT NOT NULL CHECK(length(trim(title)) > 0 AND title = trim(title)),
                description TEXT NOT NULL DEFAULT '',
                duration_minutes INTEGER NOT NULL CHECK(duration_minutes BETWEEN 1 AND 1440)
            ) STRICT;
            """;
        command.ExecuteNonQuery();
    }

    private static void CreateOutOfOfficeTables(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE jira_work_items (
                work_item_id TEXT PRIMARY KEY NOT NULL,
                jira_id TEXT NOT NULL COLLATE NOCASE UNIQUE CHECK(length(trim(jira_id)) > 0 AND jira_id = trim(jira_id)),
                title TEXT NOT NULL CHECK(length(trim(title)) > 0 AND title = trim(title))
            ) STRICT;
            CREATE TABLE out_of_office_selection (
                id INTEGER PRIMARY KEY CHECK(id = 1),
                work_item_id TEXT REFERENCES jira_work_items(work_item_id) ON DELETE RESTRICT
            ) STRICT;
            CREATE TABLE workdays (
                work_date TEXT PRIMARY KEY NOT NULL CHECK(length(work_date) = 10 AND work_date GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'),
                day_type TEXT NOT NULL CHECK(day_type = 'OutOfOffice')
            ) STRICT;
            CREATE INDEX workdays_date ON workdays(work_date);
            """;
        command.ExecuteNonQuery();
    }

    private static void SetSchemaVersion(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA user_version = {version};";
        command.ExecuteNonQuery();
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

    private static void EnsureOrdinaryDay(SqliteConnection connection, SqliteTransaction transaction, DateOnly date)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM workdays WHERE work_date = $date);";
        command.Parameters.AddWithValue("$date", FormatDate(date));

        if (Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
        {
            throw new WorkEntryStoreException("Ordinary work entries cannot be changed on an Out of Office day.",
                failureReason: WorkdayFailure.OutOfOffice);
        }
    }

    public Task<IReadOnlyDictionary<DateOnly, TransferStatus>> ReadTransfersAsync(DateOnly fromInclusive,
        DateOnly beforeExclusive, CancellationToken cancellationToken = default) =>
        ExecuteAsync<IReadOnlyDictionary<DateOnly, TransferStatus>>(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT status.work_date, status.jira,
                    CASE WHEN day.work_date IS NULL THEN status.mywork ELSE NULL END
                FROM transfer_status AS status
                LEFT JOIN workdays AS day ON day.work_date = status.work_date
                WHERE status.work_date >= $from AND status.work_date < $before
                UNION ALL
                SELECT day.work_date, 0, NULL
                FROM workdays AS day
                LEFT JOIN transfer_status AS status ON status.work_date = day.work_date
                WHERE day.work_date >= $from AND day.work_date < $before AND status.work_date IS NULL;
                """;
            command.Parameters.AddWithValue("$from", FormatDate(fromInclusive));
            command.Parameters.AddWithValue("$before", FormatDate(beforeExclusive));
            using var reader = command.ExecuteReader();
            var result = new Dictionary<DateOnly, TransferStatus>();

            while (reader.Read())
            {
                result.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    new TransferStatus(reader.GetInt64(1) != 0, reader.IsDBNull(2) ? null : reader.GetInt64(2) != 0));
            }

            return result;
        }, cancellationToken);

    public Task<IReadOnlyList<JiraWorkItem>> ReadJiraWorkItemsAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync<IReadOnlyList<JiraWorkItem>>(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT work_item_id, jira_id, title FROM jira_work_items ORDER BY jira_id COLLATE NOCASE;";
            using var reader = command.ExecuteReader();
            var items = new List<JiraWorkItem>();

            while (reader.Read())
            {
                items.Add(new JiraWorkItem(Guid.ParseExact(reader.GetString(0), "D"), reader.GetString(1), reader.GetString(2)));
            }

            return items.AsReadOnly();
        }, cancellationToken);

    public Task<IReadOnlyList<EntryTemplate>> ReadTemplatesAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync<IReadOnlyList<EntryTemplate>>(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT template_id, name, jira_id, title, description, duration_minutes FROM entry_templates ORDER BY name_key, name COLLATE BINARY;";
            using var reader = command.ExecuteReader();
            var templates = new List<EntryTemplate>();

            while (reader.Read())
            {
                templates.Add(ReadTemplate(reader));
            }

            return templates.AsReadOnly();
        }, cancellationToken);

    public Task<EntryTemplate> AddTemplateAsync(EntryTemplateValues values,
        CancellationToken cancellationToken = default) => ExecuteAsync(connection =>
    {
        using var transaction = connection.BeginTransaction();
        EnsureUniqueTemplateName(connection, transaction, values.NameKey, null);
        var template = new EntryTemplate(Guid.NewGuid(), values.Name, values.JiraId, values.Title,
            values.Description, values.DurationMinutes);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO entry_templates(template_id, name, name_key, jira_id, title, description, duration_minutes) VALUES($id, $name, $nameKey, $jira, $title, $description, $minutes);";
        BindTemplate(command, template.Id, values);
        command.ExecuteNonQuery();
        transaction.Commit();

        return template;
    }, cancellationToken);

    public Task<EntryTemplate?> UpdateTemplateAsync(Guid id, EntryTemplateValues values,
        CancellationToken cancellationToken = default) => ExecuteAsync<EntryTemplate?>(connection =>
    {
        using var transaction = connection.BeginTransaction();
        using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = "SELECT EXISTS(SELECT 1 FROM entry_templates WHERE template_id = $id);";
        exists.Parameters.AddWithValue("$id", id.ToString("D"));

        if (Convert.ToInt64(exists.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
        {
            return null;
        }

        EnsureUniqueTemplateName(connection, transaction, values.NameKey, id);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE entry_templates SET name = $name, name_key = $nameKey, jira_id = $jira, title = $title, description = $description, duration_minutes = $minutes WHERE template_id = $id;";
        BindTemplate(command, id, values);
        command.ExecuteNonQuery();
        transaction.Commit();

        return new EntryTemplate(id, values.Name, values.JiraId, values.Title, values.Description,
            values.DurationMinutes);
    }, cancellationToken);

    public Task<bool> DeleteTemplateAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM entry_templates WHERE template_id = $id;";
            command.Parameters.AddWithValue("$id", id.ToString("D"));

            return command.ExecuteNonQuery() == 1;
        }, cancellationToken);

    private static void EnsureUniqueTemplateName(SqliteConnection connection, SqliteTransaction transaction,
        string nameKey, Guid? excludedId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM entry_templates WHERE name_key = $nameKey AND ($excludedId IS NULL OR template_id <> $excludedId));";
        command.Parameters.AddWithValue("$nameKey", nameKey);
        command.Parameters.AddWithValue("$excludedId", excludedId.HasValue ? excludedId.Value.ToString("D") : DBNull.Value);

        if (Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
        {
            throw new EntryTemplateDuplicateNameException();
        }
    }

    private static void BindTemplate(SqliteCommand command, Guid id, EntryTemplateValues values)
    {
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$name", values.Name);
        command.Parameters.AddWithValue("$nameKey", values.NameKey);
        command.Parameters.AddWithValue("$jira", values.JiraId);
        command.Parameters.AddWithValue("$title", values.Title);
        command.Parameters.AddWithValue("$description", values.Description);
        command.Parameters.AddWithValue("$minutes", values.DurationMinutes);
    }

    public Task<Guid?> ReadSelectedWorkItemIdAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync<Guid?>(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT work_item_id FROM out_of_office_selection WHERE id = 1;";
            var selected = command.ExecuteScalar() as string;

            return selected is null ? null : Guid.ParseExact(selected, "D");
        }, cancellationToken);

    public Task<JiraWorkItem?> AddJiraWorkItemAsync(string jiraId, string title,
        CancellationToken cancellationToken = default) => ExecuteAsync<JiraWorkItem?>(connection =>
    {
        var item = new JiraWorkItem(Guid.NewGuid(), jiraId.Trim(), title.Trim());
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO jira_work_items(work_item_id, jira_id, title) VALUES($id, $jira, $title);";
        command.Parameters.AddWithValue("$id", item.Id.ToString("D"));
        command.Parameters.AddWithValue("$jira", item.JiraId);
        command.Parameters.AddWithValue("$title", item.Title);
        command.ExecuteNonQuery();

        return item;
    }, cancellationToken);

    public Task<JiraWorkItem?> UpdateJiraWorkItemAsync(Guid id, string jiraId, string title,
        CancellationToken cancellationToken = default) => ExecuteAsync<JiraWorkItem?>(connection =>
    {
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE jira_work_items SET jira_id = $jira, title = $title WHERE work_item_id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$jira", jiraId.Trim());
        command.Parameters.AddWithValue("$title", title.Trim());

        if (command.ExecuteNonQuery() != 1)
        {
            return null;
        }

        return new JiraWorkItem(id, jiraId.Trim(), title.Trim());
    }, cancellationToken);

    public Task<bool> DeleteJiraWorkItemAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM jira_work_items WHERE work_item_id = $id AND NOT EXISTS (SELECT 1 FROM out_of_office_selection WHERE id = 1 AND work_item_id = $id);";
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            var deleted = command.ExecuteNonQuery() == 1;
            transaction.Commit();

            return deleted;
        }, cancellationToken);

    public Task<bool> SelectOutOfOfficeWorkItemAsync(Guid? id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            using var transaction = connection.BeginTransaction();

            if (id.HasValue)
            {
                using var exists = connection.CreateCommand();
                exists.Transaction = transaction;
                exists.CommandText = "SELECT EXISTS(SELECT 1 FROM jira_work_items WHERE work_item_id = $id);";
                exists.Parameters.AddWithValue("$id", id.Value.ToString("D"));

                if (Convert.ToInt64(exists.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                {
                    return false;
                }
            }

            using var select = connection.CreateCommand();
            select.Transaction = transaction;
            select.CommandText = "INSERT INTO out_of_office_selection(id, work_item_id) VALUES(1, $id) ON CONFLICT(id) DO UPDATE SET work_item_id = excluded.work_item_id;";
            select.Parameters.AddWithValue("$id", id.HasValue ? id.Value.ToString("D") : DBNull.Value);
            select.ExecuteNonQuery();
            transaction.Commit();

            return true;
        }, cancellationToken);

    public Task<bool> SetTransferAsync(DateOnly date, TransferSystem system, bool confirmed,
        CancellationToken cancellationToken = default) => ExecuteAsync(connection =>
    {
        if (system is not (TransferSystem.Jira or TransferSystem.MyWork))
        {
            throw new ArgumentOutOfRangeException(nameof(system));
        }

        using var transaction = connection.BeginTransaction();
        using (var dayType = connection.CreateCommand())
        {
            dayType.Transaction = transaction;
            dayType.CommandText = "SELECT EXISTS(SELECT 1 FROM workdays WHERE work_date = $date);";
            dayType.Parameters.AddWithValue("$date", FormatDate(date));
            var isOutOfOffice = Convert.ToInt64(dayType.ExecuteScalar(), CultureInfo.InvariantCulture) != 0;

            if (isOutOfOffice && system == TransferSystem.MyWork)
            {
                return false;
            }
        }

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

    public Task<WorkdaySnapshot> ReadDayAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        ExecuteAsync(connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            var day = ReadDay(connection, transaction, date);
            transaction.Commit();

            return day;
        }, cancellationToken);

    public Task<WorkdayChangeResult> MarkOutOfOfficeAsync(DateOnly date, WorkdaySnapshot expected,
        Guid selectedWorkItemId, CancellationToken cancellationToken = default) => ExecuteAsync(connection =>
    {
        using var transaction = connection.BeginTransaction();
        var current = ReadDay(connection, transaction, date);

        if (!SameSnapshot(current, expected))
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.StateChanged);
        }

        using var selection = connection.CreateCommand();
        selection.Transaction = transaction;
        selection.CommandText = "SELECT work_item_id FROM out_of_office_selection WHERE id = 1;";
        var selectedId = selection.ExecuteScalar() as string;

        if (!Guid.TryParse(selectedId, out var currentSelection) || currentSelection != selectedWorkItemId)
        {
            return WorkdayChangeResult.Failure(selectedId is null
                ? WorkdayChangeFailure.NoWorkItemSelected
                : WorkdayChangeFailure.WorkItemChanged);
        }

        using var itemCommand = connection.CreateCommand();
        itemCommand.Transaction = transaction;
        itemCommand.CommandText = "SELECT jira_id, title FROM jira_work_items WHERE work_item_id = $id;";
        itemCommand.Parameters.AddWithValue("$id", selectedWorkItemId.ToString("D"));
        using var itemReader = itemCommand.ExecuteReader();

        if (!itemReader.Read())
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.WorkItemChanged);
        }

        var jiraId = itemReader.GetString(0);
        var title = itemReader.GetString(1);
        itemReader.Close();

        using (var remove = connection.CreateCommand())
        {
            remove.Transaction = transaction;
            remove.CommandText = "DELETE FROM work_entries WHERE work_date = $date;";
            remove.Parameters.AddWithValue("$date", FormatDate(date));
            remove.ExecuteNonQuery();
        }

        using (var add = connection.CreateCommand())
        {
            add.Transaction = transaction;
            add.CommandText = "INSERT INTO work_entries(entry_id, work_date, jira_id, title, description, duration_minutes) VALUES($id, $date, $jira, $title, '', $minutes);";
            add.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            add.Parameters.AddWithValue("$date", FormatDate(date));
            add.Parameters.AddWithValue("$jira", jiraId);
            add.Parameters.AddWithValue("$title", title);
            add.Parameters.AddWithValue("$minutes", WorkdayTotals.TargetMinutes);
            add.ExecuteNonQuery();
        }

        using (var mark = connection.CreateCommand())
        {
            mark.Transaction = transaction;
            mark.CommandText = "INSERT INTO workdays(work_date, day_type) VALUES($date, 'OutOfOffice') ON CONFLICT(work_date) DO UPDATE SET day_type = excluded.day_type;";
            mark.Parameters.AddWithValue("$date", FormatDate(date));
            mark.ExecuteNonQuery();
        }

        EntryChanged(connection, transaction, date);
        transaction.Commit();

        return WorkdayChangeResult.Success();
    }, cancellationToken);

    public Task<WorkdayChangeResult> ReturnToOrdinaryAsync(DateOnly date, WorkdaySnapshot expected,
        CancellationToken cancellationToken = default) => ExecuteAsync(connection =>
    {
        using var transaction = connection.BeginTransaction();
        var current = ReadDay(connection, transaction, date);

        if (!SameSnapshot(current, expected))
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.StateChanged);
        }

        if (current.Type != WorkdayType.OutOfOffice)
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.StateChanged);
        }

        using (var remove = connection.CreateCommand())
        {
            remove.Transaction = transaction;
            remove.CommandText = "DELETE FROM work_entries WHERE work_date = $date; DELETE FROM workdays WHERE work_date = $date;";
            remove.Parameters.AddWithValue("$date", FormatDate(date));
            remove.ExecuteNonQuery();
        }

        EntryChanged(connection, transaction, date);
        transaction.Commit();

        return WorkdayChangeResult.Success();
    }, cancellationToken);

    private static WorkdaySnapshot ReadDay(SqliteConnection connection, SqliteTransaction transaction, DateOnly date)
    {
        using var type = connection.CreateCommand();
        type.Transaction = transaction;
        type.CommandText = "SELECT day_type FROM workdays WHERE work_date = $date;";
        type.Parameters.AddWithValue("$date", FormatDate(date));
        var workdayType = type.ExecuteScalar() as string;
        var dayType = workdayType == "OutOfOffice" ? WorkdayType.OutOfOffice : WorkdayType.Ordinary;

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {Columns} FROM work_entries WHERE work_date = $date ORDER BY creation_order;";
        command.Parameters.AddWithValue("$date", FormatDate(date));
        using var reader = command.ExecuteReader();
        var entries = new List<WorkEntry>();

        while (reader.Read())
        {
            entries.Add(ReadEntry(reader));
        }

        return new WorkdaySnapshot(date, entries.AsReadOnly(), dayType);
    }

    private static bool SameSnapshot(WorkdaySnapshot actual, WorkdaySnapshot expected) =>
        actual.Date == expected.Date && actual.Type == expected.Type && actual.Entries.SequenceEqual(expected.Entries);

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
                    ? "SELECT work_date FROM (SELECT work_date FROM work_entries WHERE work_date >= $from AND work_date < $before UNION SELECT work_date FROM workdays WHERE work_date >= $from AND work_date < $before) ORDER BY work_date DESC;"
                    : "SELECT work_date FROM (SELECT work_date FROM work_entries WHERE work_date < $before UNION SELECT work_date FROM workdays WHERE work_date < $before) ORDER BY work_date DESC LIMIT $limit;";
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

            var outOfOfficeDates = new HashSet<DateOnly>();
            using (var types = connection.CreateCommand())
            {
                types.Transaction = transaction;
                types.CommandText = fromInclusive.HasValue
                    ? "SELECT work_date FROM workdays WHERE work_date >= $from AND work_date < $before;"
                    : "SELECT work_date FROM workdays WHERE work_date < $before;";
                types.Parameters.AddWithValue("$before", FormatDate(beforeExclusive));

                if (fromInclusive.HasValue)
                {
                    types.Parameters.AddWithValue("$from", FormatDate(fromInclusive.Value));
                }

                using var reader = types.ExecuteReader();

                while (reader.Read())
                {
                    outOfOfficeDates.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
                }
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

                days.Add(new WorkdaySnapshot(date, entries.AsReadOnly(),
                    outOfOfficeDates.Contains(date) ? WorkdayType.OutOfOffice : WorkdayType.Ordinary));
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
            EnsureOrdinaryDay(connection, transaction, date);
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
            EnsureOrdinaryDay(connection, transaction, date);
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
            EnsureOrdinaryDay(connection, transaction, date);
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

    private static EntryTemplate ReadTemplate(SqliteDataReader reader) =>
        new(Guid.ParseExact(reader.GetString(0), "D"), reader.GetString(1), reader.GetString(2),
            reader.GetString(3), reader.GetString(4), reader.GetInt32(5));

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
