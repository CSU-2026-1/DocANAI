using DocANAI.Persistence.Context;
using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Entities.Priorities;
using DocANAI.Persistence.Entities.Users;
using DocANAI.Persistence.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DocANAI.Persistence.Seeder;

public sealed class DatabaseSeeder : IDatabaseSeeder
{
    private readonly PostgreSqlDbContext _dbContext;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(PostgreSqlDbContext dbContext, ILogger<DatabaseSeeder> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task SeedAsync(string environment, CancellationToken ct = default)
    {
        _logger.LogInformation("Starting database seeding for environment: {Environment}", environment);
        
        bool prioritiesChanged = await SeedPrioritiesAsync(ct);
        bool modelsChanged = await SeedAIModelsAsync(ct);
        bool usersChanged = await SeedUsersAsync(ct);
        
        bool devDataChanged = false;
        
        bool hasChanges = prioritiesChanged || modelsChanged || usersChanged || devDataChanged;

        if (hasChanges)
        {
            await _dbContext.SaveChangesAsync(ct);
            _logger.LogInformation("Database seeded successfully.");
        }
        else
        {
            _logger.LogInformation("No changes detected. Seeding skipped.");
        }
    }

    private async Task<bool> SeedPrioritiesAsync(CancellationToken ct)
    {
        if (await _dbContext.PriorityLevels.AnyAsync(ct)) return false;

        var normalLevel = PriorityLevel.Create("normal", 1);
        await _dbContext.PriorityLevels.AddAsync(normalLevel, ct);

        var priorityId = IdOf<Priority>.From(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        var priority = Priority.Create(priorityId, normalLevel);

        await _dbContext.Priorities.AddAsync(priority, ct);
        _logger.LogInformation("Priorities seeded successfully.");
        return true;
    }
    
    private static readonly (Guid Id, string Name, string Version)[] SeedModels =
    [
        (Guid.Parse("63e52989-344f-4800-9985-cba678713920"), "gemma3", "4b")
    ];

    private async Task<bool> SeedAIModelsAsync(CancellationToken ct)
    {
        var changed = false;

        foreach (var (id, name, version) in SeedModels)
        {
            if (await _dbContext.AIModels.AnyAsync(m => m.Name == name && m.Version == version, ct))
                continue;

            await _dbContext.AIModels.AddAsync(AIModel.Create(IdOf<AIModel>.From(id), name, version), ct);
            _logger.LogInformation("AI model {Name}:{Version} seeded.", name, version);
            changed = true;
        }

        return changed;
    }
    
    private async Task<bool> SeedUsersAsync(CancellationToken ct)
    {
        var adminId = IdOf<User>.From(Guid.Empty);
        if (await _dbContext.Users.AnyAsync(u => u.Id == adminId, ct)) return false;
        
        const string secureBcryptHash = "$2a$11$qR3Y5vjP2wO18u.Y9G4vK.m7B9e.vOaE6UoO9uV7Xb0Wd9/g9fK8G";

        var adminUser = User.Create(
            adminId,
            "admin",
            secureBcryptHash,
            UserType.Premium // Значение 1 в вашем enum
        );

        await _dbContext.Users.AddAsync(adminUser, ct);
        _logger.LogInformation("-> Default admin user queued for insert.");
        return true;
    }
}