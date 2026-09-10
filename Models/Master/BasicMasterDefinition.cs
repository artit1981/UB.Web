namespace UB.Web.Models.Master;

public sealed class BasicMasterDefinition
{
    public string Key { get; init; } = string.Empty;
    public string TableName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string CodeThaiLabel { get; init; } = "รหัส";
    public string CodeEngLabel { get; init; } = "รหัสอังกฤษ";
    public string RemarkLabel { get; init; } = "หมายเหตุ";
    public string SearchPlaceholder { get; init; } = "ค้นหารหัส / ชื่อ";
}
