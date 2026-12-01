using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Repositories.AIModels;
using DocANAI.Persistence.ValueObjects;

namespace DocANAI.Worker.Tests.IntegrationTests;

public class AIModelsRepositoryTests : PostgresTestBase
{
    [Test]
    public async Task get_available_models_excludes_disabled_model()
    {
        var disabledModel = AIModel.Create(IdOf<AIModel>.New(), $"disabled-{Guid.NewGuid():N}", "1b");
        disabledModel.ToggleAvailabilityStatus(false);

        await using (var db = CreateDbContext())
        {
            db.AIModels.Add(disabledModel);
            await db.SaveChangesAsync();
        }

        await using var context = CreateDbContext();
        var models = await new AIModelsRepository(context).GetAvailableModelsAsync();

        Assert.That(models.Any(m => m.Id == disabledModel.Id), Is.False);
        Assert.That(models.Any(m => m.Id == SeededModelId), Is.True);
    }
}