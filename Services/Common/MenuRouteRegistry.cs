using UB.Web.Models.Common;

namespace UB.Web.Services.Common;

public static class MenuRouteRegistry
{
    private static readonly IReadOnlyDictionary<string, string> Routes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Main
            ["Main"] = "/main",

            // Owner (UserID 1) tab and member subscription (virtual menus, see MenuService)
            ["OwnerMembers"] = "/owner/members", ["OwnerPayments"] = "/subscription/admin", ["OwnerPlans"] = "/owner/plans",
            ["MemberSubscription"] = "/subscription",

            // Customer / Accounts
            ["Account"] = "/customer",
            ["Accounts"] = "/customer",
            ["AccountControl"] = "/customer",
            ["AccountsBar"] = "/customer",
            ["Customer"] = "/customer",
            ["ลูกค้า"] = "/customer",
            ["ข้อมูลลูกค้า"] = "/customer",

            // Sales order (legacy MasterType.SellOrders = 34, menu Orders / OrderBar)
            ["Orders"] = "/sales-order",
            ["Order"] = "/sales-order",
            ["OrderBar"] = "/sales-order",
            ["OrderControl"] = "/sales-order",
            ["SellOrders"] = "/sales-order",
            ["ใบสั่งขาย"] = "/sales-order",

            ["StockIn"] = "/stock-in",
            ["StockInBar"] = "/stock-in",
            ["StockInControl"] = "/stock-in",
            ["นำสินค้าเข้าระบบ"] = "/stock-in",
            ["ReceiptBuy"] = "/receipt-buy",
            ["ReceiptBuyBar"] = "/receipt-buy",
            ["ReceiptCut"] = "/receipt-cut",
            ["ReceiptCutBar"] = "/receipt-cut",
            ["ตัดรับชำระ"] = "/receipt-cut",
            ["ใบเสร็จรับเงิน/ชำระเงิน(ซื้อ)"] = "/receipt-buy",
            ["AddCreditBuy"] = "/add-credit-buy",
            ["AddCreditBuyBar"] = "/add-credit-buy",
            ["ตั้งลูกหนี้(ซื้อ)"] = "/add-credit-buy",
            ["ReduceCreditBuy"] = "/reduce-credit-buy",
            ["ReduceCreditBuyBar"] = "/reduce-credit-buy",
            ["บันทึกลดหนี้(ซื้อ)"] = "/reduce-credit-buy",
            ["Claim"] = "/claim", ["ClaimBar"] = "/claim", ["รับแจ้งเคลม"] = "/claim",
            ["Expose"] = "/expose", ["ExposeBar"] = "/expose", ["ทำรายการเบิก"] = "/expose",
            ["ClaimOut"] = "/claim-out", ["ClaimOutBar"] = "/claim-out", ["แจ้งเคลม Supplier"] = "/claim-out",
            ["ClaimResult"] = "/claim-result", ["ClaimResultBar"] = "/claim-result", ["ผลการเคลม Supplier"] = "/claim-result",
            ["ClaimReturn"] = "/claim-return", ["ClaimReturnBar"] = "/claim-return", ["เคลม(ส่งคืน)"] = "/claim-return",
            ["InformPrice"] = "/inform-price", ["InformPriceBar"] = "/inform-price", ["ระบบแจ้งราคาขาย"] = "/inform-price",
            ["InformPricePro"] = "/inform-price-pro", ["InformPriceProBar"] = "/inform-price-pro", ["กำหนดราคาสินค้า"] = "/inform-price-pro",
            ["InformPriceBuy"] = "/inform-price-buy", ["InformPriceBuyBar"] = "/inform-price-buy", ["ระบบแจ้งราคาซื้อ"] = "/inform-price-buy",
            ["Commission"] = "/commission", ["CommissionBar"] = "/commission", ["คอมมิชชั่น"] = "/commission",
            ["CommissionReport"] = "/commission-report", ["CommissionReportBar"] = "/commission-report", ["รายงานคอมมิชชั่น"] = "/commission-report",
            ["ShippingRecord"] = "/shipping-record", ["ShippingRecordBar"] = "/shipping-record", ["การบันทึกส่งของ"] = "/shipping-record",
            ["ShippingRec2"] = "/shipping-record2", ["ShippingRecord2Bar"] = "/shipping-record2", ["เพิ่มงานส่งของ"] = "/shipping-record2",
            ["ImportOnlineSales"] = "/import-online-sales", ["ImportOnlineSalesBar"] = "/import-online-sales", ["Import Online Sales"] = "/import-online-sales",
            ["ReportSellAnalyze"] = "/report/sell-analyze", ["ReportSellAnalyzeBar"] = "/report/sell-analyze", ["รายงานวิเคราะห์ยอดขาย"] = "/report/sell-analyze",
            ["ReportDeal"] = "/report/deal", ["ReportDealBar"] = "/report/deal", ["รายงานการรับ/จ่ายชำระหนี้"] = "/report/deal",
            ["ReportDebtAnalyst"] = "/report/debt-analyst", ["ReportDebtAnalystBar"] = "/report/debt-analyst", ["รายงานวิเคราะห์อายุลูกหนี้/เจ้าหนี้"] = "/report/debt-analyst",
            ["StockReport"] = "/report/stock", ["StockReportBar"] = "/report/stock", ["รายงานมูลค่าสต๊อกคลังสินค้า"] = "/report/stock",
            ["Dashboard"] = "/dashboard", ["DashboardBar"] = "/dashboard",
            ["DashboardCommission"] = "/dashboard-commission", ["DashboardCommissionBar"] = "/dashboard-commission", ["Dashboard Commission"] = "/dashboard-commission",
            // Export buttons: these menus only carry the privilege of the Export button of the screen (see ExportCsvButton)
            ["InformPriceProExport"] = "/export/inform-price-pro", ["InformPriceProExportBar"] = "/export/inform-price-pro", ["กำหนดราคาสินค้า (Export)"] = "/export/inform-price-pro",
            ["OrderSellHisExp"] = "/export/sell-history", ["OrderSellHisExpBar"] = "/export/sell-history", ["ประวัติการขาย (Export)"] = "/export/sell-history",
            ["OrderHisExport"] = "/export/order-history", ["OrderHisExportBar"] = "/export/order-history", ["ประวัติการซื้อ-ขายสินค้า[Export]"] = "/export/order-history",
            ["NotiNotAssign"] = "/noti-not-assign", ["NotiNotAssignBar"] = "/noti-not-assign", ["แจ้งเตือนไม่บันทึกส่งของ"] = "/noti-not-assign",
            ["NotiNotSuccess"] = "/noti-not-success", ["NotiNotSuccessBar"] = "/noti-not-success", ["แจ้งเตือน่บันทึกส่งของไม่สำเร็จ"] = "/noti-not-success", ["แจ้งเตือนบันทึกส่งของไม่สำเร็จ"] = "/noti-not-success",
            ["ReceiptHis"] = "/report/receipt-history", ["ReceiptHisBar"] = "/report/receipt-history", ["ประวัติการรับชำระ"] = "/report/receipt-history",
            ["Overdue"] = "/overdue", ["OverdueBar"] = "/overdue", ["Overdue Bill"] = "/overdue",
            ["OrderSellHis"] = "/report/sell-history", ["OrderSellHisBar"] = "/report/sell-history", ["ประวัติการขาย"] = "/report/sell-history",
            ["OrderHis"] = "/report/order-history", ["OrderHisBar"] = "/report/order-history", ["ประวัติการซื้อ-ขายสินค้า"] = "/report/order-history",
            ["Notify"] = "/notify", ["NotifyBar"] = "/notify", ["ข้อความแจ้งเตือน"] = "/notify",
            ["ApproveUser"] = "/approve-user", ["ApproveUserBar"] = "/approve-user", ["ผู้อนุมัติ"] = "/approve-user",
            ["ApproveTX"] = "/approve-tx", ["ApproveTXBar"] = "/approve-tx", ["อนุมัติรายการ"] = "/approve-tx",
            ["RecordCheque"] = "/record-cheque", ["RecordChequeBar"] = "/record-cheque", ["บันทึกเช็ค"] = "/record-cheque",
            ["CashRecord"] = "/cash-record", ["CashRecordBar"] = "/cash-record", ["บันทึกเงินสดย่อย"] = "/cash-record",
            ["BankAccountRecord"] = "/bank-account-record", ["BankAccountRecordBar"] = "/bank-account-record", ["บันทึกยอดธนาคาร"] = "/bank-account-record",
            ["MakePO"] = "/make-po", ["MakePOBar"] = "/make-po", ["สร้างใบสั่งซื้อ"] = "/make-po",
            ["CancelPO"] = "/cancel-po", ["CancelPOBar"] = "/cancel-po", ["ยกเลิกใบสั่งซื้อ"] = "/cancel-po",
            ["Asset"] = "/asset",
            ["AssetBar"] = "/asset",
            ["บันทึกค่าใช้จ่ายอื่นๆ"] = "/asset",
            ["InvoiceBuy"] = "/invoice-buy",
            ["InvoiceBuyBar"] = "/invoice-buy",
            ["ใบกำกับภาษี(ซื้อ)"] = "/invoice-buy",
            ["ShipingBuy"] = "/shipping-buy",
            ["ShipingBuyBar"] = "/shipping-buy",
            ["ใบส่งของ(ซื้อ)"] = "/shipping-buy",
            ["OrderIn"] = "/purchase-order",
            ["OrderInBar"] = "/purchase-order",
            ["PurchaseOrder"] = "/purchase-order",
            ["ใบสั่งซื้อ"] = "/purchase-order",
            ["AddCredit"] = "/add-credit",
            ["AddCreditBar"] = "/add-credit",
            ["AddCreditControl"] = "/add-credit",
            ["บันทึกเพิ่มหนี้"] = "/add-credit",
            ["ReduceCredit"] = "/reduce-credit",
            ["ReduceCreditBar"] = "/reduce-credit",
            ["ReduceCreditControl"] = "/reduce-credit",
            ["บันทึกลดหนี้"] = "/reduce-credit",
            ["Receipt"] = "/receipt",
            ["ReceiptBar"] = "/receipt",
            ["ReceiptControl"] = "/receipt",
            ["ใบเสร็จรับเงิน /ชำระเงิน"] = "/receipt",
            ["Bill"] = "/bill",
            ["BillBar"] = "/bill",
            ["BillControl"] = "/bill",
            ["ใบวางบิล"] = "/bill",

            // Invoice (39) and Shipping (41)
            ["Borrow"] = "/borrow",
            ["BorrowBar"] = "/borrow",
            ["ยืมสินค้า (ขาย)"] = "/borrow",
            ["InvoiceOnline"] = "/invoice-online",
            ["InvoiceOnlineBar"] = "/invoice-online",
            ["ใบกำกับภาษีออนไลน์"] = "/invoice-online",
            ["InvoiceAbb"] = "/invoice-abb",
            ["InvoiceAbbBar"] = "/invoice-abb",
            ["ใบกำกับภาษีอย่างย่อ"] = "/invoice-abb",
            ["Invoice"] = "/invoice",
            ["InvoiceBar"] = "/invoice",
            ["InvoiceControl"] = "/invoice",
            ["ใบกำกับภาษี(ขาย)"] = "/invoice",
            ["Shiping"] = "/shipping",
            ["ShipingBar"] = "/shipping",
            ["ShipingControl"] = "/shipping",
            ["ใบส่งของ"] = "/shipping",

            // Reserve (legacy MasterType.Reserve = 53)
            ["Reserve"] = "/reserve",
            ["ReserveBar"] = "/reserve",
            ["ReserveControl"] = "/reserve",
            ["ใบสั่งจอง"] = "/reserve",

            // Quotation
            ["Quotation"] = "/quotation",
            ["Quotation2"] = "/quotation2", ["Quotation2Bar"] = "/quotation2", ["ใบเสนอราคาคู่เทียบ"] = "/quotation2",
            ["QuotationBar"] = "/quotation",
            ["QuotationControl"] = "/quotation",
            ["ใบเสนอราคา"] = "/quotation",
            ["ProductGuarantee"] = "/master/product-guarantee", ["ProductGuaranteeBar"] = "/master/product-guarantee", ["รับประกันสินค้า"] = "/master/product-guarantee",
            ["QuotationRemark"] = "/master/quotation-remark",
            ["QuotationRemarkBar"] = "/master/quotation-remark",
            ["QuotationRemarkControl"] = "/master/quotation-remark",
            ["หมายเหตุใบเสนอราคา"] = "/master/quotation-remark",

            ["Agency"] = "/agency",
            ["AgencyControl"] = "/agency",
            ["AgencyBar"] = "/agency",
            ["เจ้าหนี้"] = "/agency",

            // Contacts
            ["Contact"] = "/customer",
            ["Contacts"] = "/customer",
            ["ContactControl"] = "/customer",
            ["ContactsBar"] = "/customer",
            ["ผู้ติดต่อ"] = "/customer",

            // Company
            ["Company"] = "/company",
            ["Employee"] = "/employee",
            ["พนักงาน"] = "/employee",
            ["CompanyControl"] = "/company",
            ["CompanyList"] = "/company",
            ["frmCompany"] = "/company",
            ["บริษัท"] = "/company",

            // Basic masters
            ["Department"] = "/master/department",
            ["EmpGroup"] = "/master/emp-group",
            ["EmpGroupControl"] = "/master/emp-group",
            ["กลุ่มพนักงาน"] = "/master/emp-group",
            ["DepartmentControl"] = "/master/department",
            ["แผนก"] = "/master/department",
            ["SourceBar"] = "/master/source",
            ["Source"] = "/master/source",
            ["SourceControl"] = "/master/source",
            ["แหล่งที่มา"] = "/master/source",

            // Basic masters
            ["Prefix"] = "/master/prefix",
            ["PrefixControl"] = "/master/prefix",
            ["คำนำหน้า"] = "/master/prefix",
            ["Territory"] = "/master/territory",
            ["TerritoryControl"] = "/master/territory",
            ["เขตการขาย"] = "/master/territory",

            // Position
            ["Position"] = "/master/position",
            ["PositionControl"] = "/master/position",
            ["ตำแหน่ง"] = "/master/position",

            // Province
            ["Province"] = "/master/province",
            ["ProvinceControl"] = "/master/province",
            ["จังหวัด"] = "/master/province",
            ["CreditRole"] = "/master/credit-role",
            ["CreditRoleControl"] = "/master/credit-role",
            ["รหัสเครดิต"] = "/master/credit-role",
            ["CreditGroup"] = "/master/credit-group",
            ["CreditGroupControl"] = "/master/credit-group",
            ["กลุ่มวงเงิน"] = "/master/credit-group",
            ["Unit"] = "/master/unit",
            ["UnitControl"] = "/master/unit",
            ["หน่วยนับ"] = "/master/unit",

            // Running format
            ["RunningFormat"] = "/running-format",
            ["Running Format"] = "/running-format",
            ["รูปแบบการสร้างรหัส"] = "/running-format",
            ["RunningFormatSN"] = "/running-format-sn",
                        ["RunningFormatSNControl"] = "/running-format-sn",
                        ["RunningSNFormat"] = "/running-format-sn",
                        ["รูปแบบการสร้างรหัส SN"] = "/running-format-sn",
                        ["รูปแบบ Running SN"] = "/running-format-sn",
                        ["Serial Number"] = "/running-format-sn",

            // Product
            ["Product"] = "/product",
            ["ProductControl"] = "/product",
            ["ProductList"] = "/product",
            ["สินค้า"] = "/product",

            // Product stock inquiry
            // Tax reports
            ["ReportTaxSell"] = "/report/tax-sell",
            ["ReportTaxSellBar"] = "/report/tax-sell",
            ["รายงานภาษี"] = "/report/tax-sell",
            ["ReportTaxAtSell"] = "/report/tax-at-sell",
            ["ReportTaxAtSellBar"] = "/report/tax-at-sell",
            ["ภาษีหัก ณ ที่จ่าย"] = "/report/tax-at-sell",
            ["ReportSN"] = "/serial-barcode",
            ["ReportSNBar"] = "/serial-barcode",
            ["UpdateSN"] = "/product-sn",
            ["UpdateSNBar"] = "/product-sn",
            ["OrderSNHis"] = "/serial-history",
            ["OrderSNHisBar"] = "/serial-history",
            ["UpdateSNStatus"] = "/serial-status",
            ["UpdateSNStatusBar"] = "/serial-status",
            ["UpdateStock"] = "/update-stock",
            ["UpdateStockBar"] = "/update-stock",
            ["ProductStock"] = "/product-stock",
            ["ProductStockControl"] = "/product-stock",
            ["CheckStock"] = "/product-stock",
            ["frmCheckStock"] = "/product-stock",
            ["ตรวจสอบสต๊อก"] = "/product-stock",
            ["ตรวจสอบสินค้าในคลัง"] = "/product-stock",

            // Product masters
            ["ProductBrand"] = "/master/product-brand",
            ["ProductBrandControl"] = "/master/product-brand",
            ["ยี่ห้อสินค้า"] = "/master/product-brand",
            ["ProductType"] = "/master/product-type",
            ["ProductTypeControl"] = "/master/product-type",
            ["ประเภทสินค้า"] = "/master/product-type",
            ["ProductGroup"] = "/master/product-group",
            ["Location"] = "/master/location",
            ["LocationControl"] = "/master/location",
            ["คลังสินค้า"] = "/master/location",
            ["ProductGroupControl"] = "/master/product-group",
            ["กลุ่มสินค้า"] = "/master/product-group",
            ["Currency"] = "/master/currency",
            ["CurrencyControl"] = "/master/currency",
            ["VatType"] = "/master/vat-type",
            ["VatTypeControl"] = "/master/vat-type",
            ["รูปแบบภาษี"] = "/master/vat-type",
            ["ประเภทภาษี"] = "/master/vat-type",
            ["CashItem"] = "/master/cash-item",
            ["Activity"] = "/admin/activity",
            ["ActivityLog"] = "/admin/activity",
            ["frmActivityLog"] = "/admin/activity",
            ["การใช้งานระบบ"] = "/admin/activity",
            ["ประวัติการใช้งานระบบ"] = "/admin/activity",
            ["Admin_User"] = "/admin/user",
            ["AdminUser"] = "/admin/user",
            ["UserControl"] = "/admin/user",
            ["ผู้ใช้งาน"] = "/admin/user",
            ["ผู้ใช้งานระบบ"] = "/admin/user",
            ["กำหนดผู้ใช้งาน"] = "/admin/user",
            ["Privilege"] = "/master/privilege",
            ["PrivilegeControl"] = "/master/privilege",
            ["สิทธิ์"] = "/master/privilege",
            ["กลุ่มสิทธิ"] = "/master/privilege",
            ["สิทธิ์การใช้งาน"] = "/master/privilege",
            ["CashItemControl"] = "/master/cash-item",
            ["รายการเงินสดย่อย"] = "/master/cash-item",
            ["ข้อมูลรายการเงินสดย่อย"] = "/master/cash-item",
            ["TaxType"] = "/master/tax-type",
            ["TaxTypeControl"] = "/master/tax-type",
            ["สกุลภาษี"] = "/master/tax-type",
            ["CustomerZone"] = "/master/customer-zone",
            ["CustomerZoneControl"] = "/master/customer-zone",
            ["เขตลูกค้า"] = "/master/customer-zone",
            ["CustomerGroup"] = "/master/customer-group",
            ["CustomerGroupControl"] = "/master/customer-group",
            ["กลุ่มลูกค้า"] = "/master/customer-group",
            ["สกุลเงิน"] = "/master/currency",
            ["CriterionPrice"] = "/master/criterion-price",
            ["CriterionPriceControl"] = "/master/criterion-price",
            ["CriterionPriceBar"] = "/master/criterion-price",
            ["เกณฑ์ราคา"] = "/master/criterion-price",
            ["CompanyType"] = "/master/company-type",
            ["CompanyTypeControl"] = "/master/company-type",
            ["CompanyTypeBar"] = "/master/company-type",
            ["ประเภทบริษัท"] = "/master/company-type",
            ["IndustryType"] = "/master/industry-type",
            ["IndustryTypeControl"] = "/master/industry-type",
            ["IndustryTypeBar"] = "/master/industry-type",
            ["ประเภทอุตสาหกรรม"] = "/master/industry-type",
            ["BusinessType"] = "/master/business-type",
            ["BusinessTypeControl"] = "/master/business-type",
            ["BusinessTypeBar"] = "/master/business-type",
            ["ประเภทธุรกิจ"] = "/master/business-type",
            ["ShipingMethod"] = "/master/shipping-method",
            ["ShipingMethodControl"] = "/master/shipping-method",
            ["ShipingMethodyBar"] = "/master/shipping-method",
            ["ShippingMethod"] = "/master/shipping-method",
            ["วิธีการขนส่ง"] = "/master/shipping-method",
            ["ShipingBy"] = "/master/shipping-by",
            ["ShipingByControl"] = "/master/shipping-by",
            ["ShipingByBar"] = "/master/shipping-by",
            ["ShippingBy"] = "/master/shipping-by",
            ["ขนส่งโดย"] = "/master/shipping-by",
            ["BillMethod"] = "/master/bill-method",
            ["BillMedthod"] = "/master/bill-method",
            ["BillMethodControl"] = "/master/bill-method",
            ["BillMethodBar"] = "/master/bill-method",
            ["วิธีการวางบิล"] = "/master/bill-method",
            ["ShipingRule"] = "/master/shipping-rule",
            ["ShipingRuleControl"] = "/master/shipping-rule",
            ["ShipingRuleBar"] = "/master/shipping-rule",
            ["ShippingRule"] = "/master/shipping-rule",
            ["เงื่อนไขการขนส่ง"] = "/master/shipping-rule",
            ["OpportunityStage"] = "/master/opportunity-stage",
            ["OpportunityStageControl"] = "/master/opportunity-stage",
            ["OpportunityStageBar"] = "/master/opportunity-stage",
            ["ช่วงโอกาสทางการขาย"] = "/master/opportunity-stage",
            ["BankAccount"] = "/master/bank-account",
            ["BankAccountControl"] = "/master/bank-account",
            ["บัญชีธนาคาร"] = "/master/bank-account",
            ["ข้อมูลบัญชีธนาคาร"] = "/master/bank-account",
            ["Bank"] = "/master/bank",
            ["BankControl"] = "/master/bank",
            ["ธนาคาร"] = "/master/bank",
            ["ข้อมูลธนาคาร"] = "/master/bank",
        };

    private static readonly string[] NoScreenYet =
    {
        "opportunity", "โอกาสทางการขาย",
        "report", "รายงาน",
    };

    public static bool TryGetRoute(
        string? menuName,
        out string route)
    {
        route = string.Empty;

        if (string.IsNullOrWhiteSpace(menuName))
            return false;

        var key = menuName.Trim();

        if (Routes.TryGetValue(key, out route!))
            return true;

        // Menus whose web screen does not exist yet (or was cancelled) must not be
        // swallowed by the loose aliases below. For example "Opportunity" contains
        // "unit", "รายงานมูลค่าสต๊อกคลังสินค้า" contains "คลังสินค้า" and
        // "บันทึกยอดธนาคาร" contains "ธนาคาร". Add an exact entry to Routes when
        // one of these screens is built.
        foreach (var blocked in NoScreenYet)
        {
            if (key.Contains(blocked, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Database menu names in the legacy application are not required
        // to be identical to the display caption. Keep the registry as the
        // primary mapping, but support stable aliases used by the old app.
        // Must precede the generic "company" alias below, otherwise
        // CompanyType / ประเภทบริษัท would resolve to the company screen.
        if (key.Contains("companytype", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("company type", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ประเภทบริษัท", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/company-type";
            return true;
        }

        if (key.Contains("company", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("บริษัท", StringComparison.OrdinalIgnoreCase))
        {
            route = "/company";
            return true;
        }

        if (key.Contains("department", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("แผนก", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/department";
            return true;
        }

        if (key.Contains("source", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("แหล่งที่มา", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/source";
            return true;
        }

        if (key.Contains("prefix", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("คำนำหน้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/prefix";
            return true;
        }

        if (key.Contains("territory", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("เขตการขาย", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/territory";
            return true;
        }

        if (key.Contains("position", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ตำแหน่ง", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/position";
            return true;
        }

        if (key.Contains("province", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("จังหวัด", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/province";
            return true;
        }

        if (key.Equals("product", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("สินค้า", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("product list", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("product control", StringComparison.OrdinalIgnoreCase))
        {
            route = "/product";
            return true;
        }

        if (key.Contains("productbrand", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("product brand", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ยี่ห้อสินค้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/product-brand";
            return true;
        }

        if (key.Contains("location", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("คลังสินค้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/location";
            return true;
        }

        if (key.Contains("productgroup", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("product group", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("กลุ่มสินค้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/product-group";
            return true;
        }

        if (key.Contains("producttype", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("product type", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ประเภทสินค้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/product-type";
            return true;
        }

        if (key.Contains("unit", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("หน่วยนับ", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/unit";
            return true;
        }

        if (key.Contains("currency", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("สกุลเงิน", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/currency";
            return true;
        }

        if (key.Contains("customerzone", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("customer zone", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("เขตลูกค้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/customer-zone";
            return true;
        }

        if (key.Contains("customergroup", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("customer group", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("กลุ่มลูกค้า", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/customer-group";
            return true;
        }

        if (key.Contains("bankaccount", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("bank account", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("บัญชีธนาคาร", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ข้อมูลบัญชีธนาคาร", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/bank-account";
            return true;
        }

        if (key.Contains("bank", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ธนาคาร", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/bank";
            return true;
        }

        if (key.Contains("admin_user", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("admin user", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("usercontrol", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("ผู้ใช้งาน", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ผู้ใช้งานระบบ", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("กำหนดผู้ใช้งาน", StringComparison.OrdinalIgnoreCase))
        {
            route = "/admin/user";
            return true;
        }

        if (key.Contains("privilege", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("สิทธิ์", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("กลุ่มสิทธิ", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/privilege";
            return true;
        }

        if (key.Contains("cashitem", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("cash item", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("รายการเงินสดย่อย", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ข้อมูลรายการเงินสดย่อย", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/cash-item";
            return true;
        }

        if (key.Contains("taxtype", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("tax type", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("ประเภทภาษี", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("สกุลภาษี", StringComparison.OrdinalIgnoreCase))
        {
            route = "/master/tax-type";
            return true;
        }

        if (key.Contains("employee", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("พนักงาน", StringComparison.OrdinalIgnoreCase))
        {
            route = "/employee";
            return true;
        }

        return false;
    }

    public static bool TryGetRoute(
        MenuItemModel menu,
        out string route)
    {
        route = string.Empty;

        // Prefer the display caption first. In the legacy Menu table,
        // MenuName can be an internal/legacy identifier that is shared with
        // another screen, while MenuDisplay represents the actual menu the
        // user selected. TableName is the next strongest stable identifier,
        // followed by MenuName as the final fallback.
        return TryGetRoute(menu.MenuDisplay, out route) ||
               TryGetRoute(menu.TableName, out route) ||
               TryGetRoute(menu.MenuName, out route);
    }
}
