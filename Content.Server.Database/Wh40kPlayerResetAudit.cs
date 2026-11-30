using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public abstract partial class ServerDbContext
{
    public DbSet<Wh40kPlayerResetAudit> Wh40kPlayerResetAudits { get; set; } = null!;
}

[Table("wh40k_player_reset_audit"), Index(nameof(UserId), nameof(At))]
public sealed class Wh40kPlayerResetAudit
{
    [Key] public long Id { get; set; }
    public Guid UserId { get; set; }
    public Guid Actor { get; set; }
    [MaxLength(512)] public string Reason { get; set; } = null!;
    public DateTime At { get; set; }
}
