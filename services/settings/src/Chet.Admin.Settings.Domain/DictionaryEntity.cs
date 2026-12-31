using Chet.Admin.BuildingBlocks;

namespace Chet.Admin.Settings.Domain;

/// <summary>
/// 字典实体（父级字典 ParentId = 0，子项挂在父级下）。
/// </summary>
public sealed class DictionaryEntity : Entity<int>
{
    public string DictType { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;

    public string? Remark { get; set; }

    public int ParentId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void AssignId(int id) => Id = id;
}
