using TimesheetAssistant.Core.Features.EntryTemplates;
using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.UnitTests.Features.EntryTemplates;

public sealed class EntryTemplateServiceTests
{
    [Fact]
    public async Task SaveAsync_trims_required_values_and_persists_the_template()
    {
        // Arrange
        var store = new FakeEntryTemplateStore();
        var service = new EntryTemplateService(store);

        // Act
        var result = await service.SaveAsync(null,
            new EntryTemplateInput("  Daily  ", " PROJ-1 ", "  Fix issue  ", "  Investigate  ", "6h 12m"));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Template!.Name.ShouldBe("Daily");
        result.Template.JiraId.ShouldBe("PROJ-1");
        result.Template.Title.ShouldBe("Fix issue");
        result.Template.Description.ShouldBe("Investigate");
        result.Template.DurationMinutes.ShouldBe(372);
        store.Templates.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("", "PROJ-1", "Title", "1h", "Name")]
    [InlineData("Daily", "", "Title", "1h", "JiraId")]
    [InlineData("Daily", "PROJ-1", "", "1h", "Title")]
    [InlineData("Daily", "PROJ-1", "Title", "25h", "Duration")]
    public async Task SaveAsync_returns_field_errors_for_invalid_input(string name, string jiraId, string title,
        string duration, string expectedField)
    {
        // Arrange
        var service = new EntryTemplateService(new FakeEntryTemplateStore());

        // Act
        var result = await service.SaveAsync(null, new EntryTemplateInput(name, jiraId, title, null, duration));

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.Validation);
        result.Errors!.ShouldContainKey(expectedField);
    }

    [Fact]
    public async Task SaveAsync_rejects_names_that_only_differ_by_case_or_whitespace()
    {
        // Arrange
        var store = new FakeEntryTemplateStore();
        var service = new EntryTemplateService(store);
        (await service.SaveAsync(null, new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"))).IsSuccess.ShouldBeTrue();

        // Act
        var result = await service.SaveAsync(null,
            new EntryTemplateInput(" daily ", "PROJ-2", "Other", null, "30m"));

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.DuplicateName);
        result.Errors!.ShouldContainKey("Name");
        store.Templates.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SaveAsync_uses_the_same_case_insensitive_key_for_non_ascii_names()
    {
        // Arrange
        var service = new EntryTemplateService(new FakeEntryTemplateStore());
        (await service.SaveAsync(null, new EntryTemplateInput("Résumé", "PROJ-1", "Title", null, "1h"))).IsSuccess.ShouldBeTrue();

        // Act
        var result = await service.SaveAsync(null,
            new EntryTemplateInput("résumé", "PROJ-2", "Other", null, "30m"));

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.DuplicateName);
    }

    [Fact]
    public async Task SaveAsync_allows_updating_a_template_without_changing_its_name()
    {
        // Arrange
        var store = new FakeEntryTemplateStore();
        var service = new EntryTemplateService(store);
        var created = await service.SaveAsync(null,
            new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));

        // Act
        var result = await service.SaveAsync(created.Template!.Id,
            new EntryTemplateInput("Daily", "PROJ-1", "Updated", null, "2h"));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Template!.Title.ShouldBe("Updated");
        store.Templates.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SaveAsync_returns_not_found_when_the_template_does_not_exist()
    {
        // Arrange
        var service = new EntryTemplateService(new FakeEntryTemplateStore());

        // Act
        var result = await service.SaveAsync(Guid.NewGuid(),
            new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.NotFound);
    }

    [Fact]
    public async Task SaveAsync_rejects_an_existing_name_when_updating_a_template()
    {
        // Arrange
        var store = new FakeEntryTemplateStore();
        var service = new EntryTemplateService(store);
        var first = await service.SaveAsync(null, new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));
        var second = await service.SaveAsync(null, new EntryTemplateInput("Weekly", "PROJ-2", "Title", null, "1h"));

        // Act
        var result = await service.SaveAsync(second.Template!.Id,
            new EntryTemplateInput("daily", "PROJ-2", "Updated", null, "2h"));

        // Assert
        first.IsSuccess.ShouldBeTrue();
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.DuplicateName);
    }

    [Fact]
    public async Task SaveAsync_returns_storage_failure_when_read_fails()
    {
        // Arrange
        var store = new FakeEntryTemplateStore { ReadFailure = StoreFailure() };
        var service = new EntryTemplateService(store);

        // Act
        var result = await service.SaveAsync(null,
            new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.Storage);
    }

    [Fact]
    public async Task SaveAsync_returns_storage_failure_when_write_fails()
    {
        // Arrange
        var store = new FakeEntryTemplateStore { WriteFailure = StoreFailure() };
        var service = new EntryTemplateService(store);

        // Act
        var result = await service.SaveAsync(null,
            new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.Storage);
    }

    [Fact]
    public async Task DeleteAsync_removes_the_template()
    {
        // Arrange
        var store = new FakeEntryTemplateStore();
        var service = new EntryTemplateService(store);
        var created = await service.SaveAsync(null,
            new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));

        // Act
        var result = await service.DeleteAsync(created.Template!.Id);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        store.Templates.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteAsync_returns_not_found_when_the_template_does_not_exist()
    {
        // Arrange
        var service = new EntryTemplateService(new FakeEntryTemplateStore());

        // Act
        var result = await service.DeleteAsync(Guid.NewGuid());

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.NotFound);
    }

    [Fact]
    public async Task DeleteAsync_returns_storage_failure_when_delete_fails()
    {
        // Arrange
        var store = new FakeEntryTemplateStore { DeleteFailure = StoreFailure() };
        var service = new EntryTemplateService(store);
        var created = await service.SaveAsync(null,
            new EntryTemplateInput("Daily", "PROJ-1", "Title", null, "1h"));

        // Act
        var result = await service.DeleteAsync(created.Template!.Id);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.FailureReason.ShouldBe(EntryTemplateFailure.Storage);
        store.Templates.ShouldHaveSingleItem();
    }

    private static WorkEntryStoreException StoreFailure() => new("Simulated template storage failure.");

    private sealed class FakeEntryTemplateStore : IEntryTemplateStore
    {
        public List<EntryTemplate> Templates { get; } = [];
        public WorkEntryStoreException? ReadFailure { get; init; }
        public WorkEntryStoreException? WriteFailure { get; init; }
        public WorkEntryStoreException? DeleteFailure { get; init; }

        public Task<IReadOnlyList<EntryTemplate>> ReadTemplatesAsync(CancellationToken cancellationToken = default)
        {
            if (ReadFailure is not null)
            {
                throw ReadFailure;
            }

            return Task.FromResult<IReadOnlyList<EntryTemplate>>(Templates.ToArray());
        }

        public Task<EntryTemplate> AddTemplateAsync(EntryTemplateValues values, CancellationToken cancellationToken = default)
        {
            if (WriteFailure is not null)
            {
                throw WriteFailure;
            }

            if (Templates.Any(template => template.NameKey == values.NameKey))
            {
                throw new EntryTemplateDuplicateNameException();
            }

            var template = new EntryTemplate(Guid.NewGuid(), values.Name, values.JiraId, values.Title,
                values.Description, values.DurationMinutes);
            Templates.Add(template);

            return Task.FromResult(template);
        }

        public Task<EntryTemplate?> UpdateTemplateAsync(Guid id, EntryTemplateValues values, CancellationToken cancellationToken = default)
        {
            if (WriteFailure is not null)
            {
                throw WriteFailure;
            }

            var index = Templates.FindIndex(template => template.Id == id);
            if (index < 0)
            {
                return Task.FromResult<EntryTemplate?>(null);
            }

            var template = new EntryTemplate(id, values.Name, values.JiraId, values.Title, values.Description,
                values.DurationMinutes);
            Templates[index] = template;

            return Task.FromResult<EntryTemplate?>(template);
        }

        public Task<bool> DeleteTemplateAsync(Guid id, CancellationToken cancellationToken = default)
        {
            if (DeleteFailure is not null)
            {
                throw DeleteFailure;
            }

            return Task.FromResult(Templates.RemoveAll(template => template.Id == id) > 0);
        }
    }
}
