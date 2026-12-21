using UB.Web.Models.Master;

namespace UB.Web.Services.Master;

public static class BasicMasterCatalog
{
    private static readonly IReadOnlyDictionary<string, BasicMasterDefinition> Definitions =
        new Dictionary<string, BasicMasterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["EmpGroup"] = new()
            {
                Key = "EmpGroup",
                TableName = "EmpGroup",
                Title = "กลุ่มพนักงาน",
                Subtitle = "จัดการข้อมูลกลุ่มพนักงาน",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["Position"] = new()
            {
                Key = "Position",
                TableName = "Position",
                Title = "ตำแหน่ง",
                Subtitle = "จัดการข้อมูลตำแหน่ง",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["Territory"] = new()
            {
                Key = "Territory",
                TableName = "Territory",
                Title = "เขตการขาย",
                Subtitle = "จัดการข้อมูลเขตการขาย",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["Department"] = new()
            {
                Key = "Department",
                TableName = "Department",
                Title = "แผนก",
                Subtitle = "จัดการข้อมูลแผนก",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["Prefix"] = new()
            {
                Key = "Prefix",
                TableName = "Prefix",
                Title = "คำนำหน้า",
                Subtitle = "จัดการข้อมูลคำนำหน้า",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["ProductGroup"] = new()
            {
                Key = "ProductGroup",
                TableName = "ProductGroup",
                Title = "กลุ่มสินค้า",
                Subtitle = "จัดการข้อมูลกลุ่มสินค้า",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["Source"] = new()
            {
                Key = "Source",
                TableName = "Source",
                Title = "แหล่งที่มา",
                Subtitle = "จัดการข้อมูลแหล่งที่มา",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["CashItem"] = new()
            {
                Key = "CashItem",
                TableName = "CashItem",
                Title = "รายการเงินสดย่อย",
                Subtitle = "จัดการข้อมูลรายการเงินสดย่อย",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["TaxType"] = new()
            {
                Key = "TaxType",
                TableName = "TaxType",
                Title = "ประเภทภาษี",
                Subtitle = "จัดการข้อมูลประเภทภาษี",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["CustomerZone"] = new()
            {
                Key = "CustomerZone",
                TableName = "CustomerZone",
                Title = "เขตลูกค้า",
                Subtitle = "จัดการข้อมูลเขตลูกค้า",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["CustomerGroup"] = new()
            {
                Key = "CustomerGroup",
                TableName = "CustomerGroup",
                Title = "กลุ่มลูกค้า",
                Subtitle = "จัดการข้อมูลกลุ่มลูกค้า",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["CriterionPrice"] = new()
            {
                Key = "CriterionPrice",
                TableName = "CriterionPrice",
                Title = "เกณฑ์ราคา",
                Subtitle = "จัดการข้อมูลเกณฑ์ราคา",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["CompanyType"] = new()
            {
                Key = "CompanyType",
                TableName = "CompanyType",
                Title = "ประเภทบริษัท",
                Subtitle = "จัดการข้อมูลประเภทบริษัท",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["IndustryType"] = new()
            {
                Key = "IndustryType",
                TableName = "IndustryType",
                Title = "ประเภทอุตสาหกรรม",
                Subtitle = "จัดการข้อมูลประเภทอุตสาหกรรม",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["BusinessType"] = new()
            {
                Key = "BusinessType",
                TableName = "BusinessType",
                Title = "ประเภทธุรกิจ",
                Subtitle = "จัดการข้อมูลประเภทธุรกิจ",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["ShipingMethod"] = new()
            {
                Key = "ShipingMethod",
                // Legacy MasterType 42: the table name comes from Menu.TableName.
                MenuId = 42,
                Title = "วิธีการขนส่ง",
                Subtitle = "จัดการข้อมูลวิธีการขนส่ง",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["ShipingBy"] = new()
            {
                Key = "ShipingBy",
                // Legacy MasterType 43: the table name comes from Menu.TableName.
                MenuId = 43,
                Title = "ขนส่งโดย",
                Subtitle = "จัดการข้อมูลขนส่งโดย",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["BillMethod"] = new()
            {
                Key = "BillMethod",
                // Legacy MasterType 45: the table name comes from Menu.TableName.
                MenuId = 45,
                Title = "วิธีการวางบิล",
                Subtitle = "จัดการข้อมูลวิธีการวางบิล",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["ShipingRule"] = new()
            {
                Key = "ShipingRule",
                // Legacy MasterType 63: the table name comes from Menu.TableName.
                MenuId = 63,
                Title = "เงื่อนไขการขนส่ง",
                Subtitle = "จัดการข้อมูลเงื่อนไขการขนส่ง",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["QuotationRemark"] = new()
            {
                Key = "QuotationRemark",
                // Legacy MasterType 76: the table name comes from Menu.TableName.
                MenuId = 76,
                Title = "หมายเหตุใบเสนอราคา",
                Subtitle = "จัดการข้อมูลหมายเหตุใบเสนอราคา",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            },
            ["ProductGuarantee"] = new()
            {
                Key = "ProductGuarantee",
                // Legacy MasterType 121: the table name comes from Menu.TableName.
                MenuId = 121,
                Title = "รับประกันสินค้า",
                Subtitle = "จัดการข้อมูลระยะเวลารับประกันสินค้า",
                SearchPlaceholder = "ค้นหารหัส / ชื่อ"
            }
        };

    public static bool TryGet(string key, out BasicMasterDefinition definition) =>
        Definitions.TryGetValue(key.Trim(), out definition!);
}
