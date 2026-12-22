using System;
using System.ComponentModel.DataAnnotations;

namespace Content.Server.Database;

public abstract partial class ServerDbContext
{
    public Microsoft.EntityFrameworkCore.DbSet<Wh40kQuestProgress> Wh40kQuestProgresses { get; set; } = null!;
}

public sealed class Wh40kQuestProgress
{
    [Key] public Guid UserId { get; set; }
    [ConcurrencyCheck] public long Revision { get; set; }
    public string AttemptsJson { get; set; } = "[]";
}
