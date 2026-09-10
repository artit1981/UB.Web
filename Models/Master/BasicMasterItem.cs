namespace UB.Web.Models.Master;

/// <summary>
/// Data contract that follows the legacy MasterDAO/frmMaster fields.
/// </summary>
public sealed class BasicMasterItem
{
    public long Id { get; set; }
    public string CodeThai { get; set; } = string.Empty;
    public string CodeEng { get; set; } = string.Empty;
    public string Remark { get; set; } = string.Empty;
    public bool IsInactive { get; set; }
    public long? CreateBy { get; set; }
    public string CreateByUserName { get; set; } = string.Empty;
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public string ModifiedByUserName { get; set; } = string.Empty;
    public DateTime? ModifiedTime { get; set; }
}
