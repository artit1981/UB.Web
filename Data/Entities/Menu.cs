namespace UB.Web.Data.Entities;

public sealed class Menu
{
    public long MenuId { get; set; }

    public int? ShowMode { get; set; }

    public string? System { get; set; }

    public string? Module { get; set; }

    public string? MenuName { get; set; }

    public string? MenuDisplay { get; set; }

    public string? TableName { get; set; }

    public bool? IsVisible { get; set; }

    public bool? IsEnable { get; set; }

    public bool? IsAdd { get; set; }

    public bool? IsEdit { get; set; }

    public bool? IsDelete { get; set; }

    public bool? IsPrint { get; set; }

    public bool? IsImport { get; set; }

    public bool? IsCreateQuick { get; set; }

    public bool? IsCopy { get; set; }

    public bool? IsAssign { get; set; }

    public bool? IsConvert { get; set; }

    public ICollection<Privilege> Privileges { get; set; } = [];
}