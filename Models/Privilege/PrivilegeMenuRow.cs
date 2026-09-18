using UB.Web.Models.Common;

namespace UB.Web.Models.Privilege;

public sealed class PrivilegeMenuRow
{
    public long MenuId { get; set; }
    public int? ShowMode { get; set; }
    public string? System { get; set; }
    public string? Module { get; set; }
    public string? MenuDisplay { get; set; }
    public bool IsVisible { get; set; }
    public bool IsEnable { get; set; }
    public bool IsAdd { get; set; }
    public bool IsEdit { get; set; }
    public bool IsDelete { get; set; }
    public bool IsPrint { get; set; }
    public bool IsCreateQuick { get; set; }
    public bool IsCopy { get; set; }
    public bool IsAssign { get; set; }
    public bool IsConvert { get; set; }
    public bool IsImport { get; set; }
    public int PrivilegeData { get; set; }
    public bool IsNew { get; set; }

    public bool Get(PrivilegeFlags flag)
        => (PrivilegeData & (int)flag) != 0;

    public void Set(PrivilegeFlags flag, bool value)
    {
        if (value)
            PrivilegeData |= (int)flag;
        else
            PrivilegeData &= ~(int)flag;
    }
}

public sealed class PrivilegeListItem
{
    public long PrivilegeId { get; set; }
    public string? PrivilegeCode { get; set; }
    public string? Remark { get; set; }
    public int IsInActive { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public string? CreateByUserName { get; set; }
    public string? ModifiedByUserName { get; set; }
}
