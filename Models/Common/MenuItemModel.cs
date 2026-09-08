namespace UB.Web.Models.Common;

public sealed class MenuItemModel
{
    public long MenuId { get; set; }

    public int? ShowMode { get; set; }

    public string? System { get; set; }

    public string? Module { get; set; }

    public string? MenuName { get; set; }

    public string? MenuDisplay { get; set; }

    public string? TableName { get; set; }

    public bool IsVisible { get; set; }

    public bool IsEnable { get; set; }

    public bool CanAdd { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanPrint { get; set; }

    public bool CanImport { get; set; }

    public bool CanQuick { get; set; }

    public bool CanCopy { get; set; }

    public bool CanAssign { get; set; }

    public bool CanConvert { get; set; }
}