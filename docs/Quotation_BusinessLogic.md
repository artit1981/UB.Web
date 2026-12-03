# ใบเสนอราคา (Quotation) – สรุป Business Logic จากระบบเดิม

อ้างอิง: `CRM/frmOrderS.vb`, `DAO/OrderSDAO.vb`, `DAO/ProductListDAO.vb`, `UserControl/ucProductLists.vb`
`MasterType.Quotation = 35` (ตาราง `Orders`, `TableID = 35`) · หมายเหตุใบเสนอราคา = 76 · ฟอร์ม `frmOrderS` ใช้ร่วมกับ SellOrders/Invoice/Reserve/PO ฯลฯ

## 1. โครงสร้างข้อมูล
| ตาราง | หน้าที่ |
|---|---|
| `Orders` | หัวเอกสารทุกประเภท แยกด้วย `TableID` (Quotation=35) |
| `ProductList` | รายการสินค้า `RefID = OrderID`, `RefTable = "Quotation"` |
| `Note` | หมายเหตุหัวเอกสาร `RefTable="Quotation"`; หมายเหตุสินค้า `RefTable="Quotation_PRO"` |
| `FileAttach` | ไฟล์แนบ `RefTable="Quotation"` |
| `Pledge`, `TaxOrder` | มัดจำ / ภาษีหัก ณ ที่จ่าย (ไม่ใช้ใน Quotation ส่วนใหญ่ → Phase หลัง) |

คอลัมน์สำคัญของ `Orders`: OrderID, TableID, OrderCode, OrderDate, ExpireDate, QuotationDays, CustomerID, EmpID, SaleOwnerID, CreditRuleID, VatTypeID, CurrencyID, ExchangeRate, ShipingByID, **ShipingMethodeID**, ShipingRuleID, **BillMedthodID** (สะกดผิดตามของเดิม), ShipingDate, PayType, PO, OrderStatus, OrderStatus2, IsCancel, CancelRemark, IsNotPass, Total, DiscountPercen, DiscountAmount, VatPercen, VatAmount, IsEditVat, GrandTotal, PledgeTotal, Remark, SendBy, QuotationRemarkID, CampaignID, IsMass, + Create/Modified/IsInActive/IsDelete.

คอลัมน์ `ProductList`: ProductListID, SEQ, RefID, RefTable, ProductID, ProductName, ProductNameExt, UnitID, UnitMainID, RateUnit, AdjustUnit, Units, Price, PriceMain, Discount, Cost, Total, Remark, LocationDTLID, IsShow, IsMerge, IsDelete, IsConfirm, ProductListRefID1–5 (+UnitRef1–5), RealPrice, ClaimRemark/Result.

## 2. สถานะ (OrderStatus)
- สร้างใหม่ → `Open`; ถ้าเปิดตั้งค่า `gIsApproveQua` → `WaitApprove` (+ บันทึก ApproveTX)
- ยกเลิก (`IsCancel` เปลี่ยนจาก false→true): เก็บสถานะเดิมใน `OrderStatus2`, ตั้ง `OrderStatus = Cancel`; ยกเลิกการยกเลิก → คืน `OrderStatus2` (ว่าง/Cancel → `Open`)
- `Close` เมื่อถูกแปลงเป็นใบสั่งขาย (SellOrders) ผ่าน `RefToOrderID` (อัปเดตสถานะต้นทาง)
- `NotApprove` → ปล่อยสถานะเอกสารต้นทางกลับเป็น Open

## 3. การคำนวณ (frmOrderS.Calculation)
```
Total      = Σ ProductList.Total          (Total ต่อบรรทัด = Units × Price − Discount)
VatType E (แยกนอก): AfterPledge = Total − Pledge ; AfterDis = AfterPledge − DiscountAmount ; Vat = AfterDis × VatPercen/100
VatType I (รวมใน) : Total' = Total × 100/(100+VatPercen) แล้วคำนวณเหมือน E
VatType N (ไม่มี) : Vat = 0
ถ้า IsEditVat ไม่ติ๊ก → VatAmount = ค่าคำนวณ (ติ๊ก = ผู้ใช้แก้เอง)
GrandTotal = (AfterDis + Vat − TaxTotal) × ExchangeRate
```
- DiscountPercen จำกัด 0–100; แก้ % → `DiscountAmount = AfterPledge × %/100`; แก้จำนวนเงิน → `% = Amt×100/AfterPledge`
- ถ้า Total = 0 ทุกยอดเป็น 0
- VatType มี VatPercen ของตัวเอง (`InitialVatType` โหลดจากตาราง VatType, mVatType = E/I/N)
- เลือกสกุลเงิน → ดึง ExchangeRate; เลือกเงื่อนไขเครดิต (CreditRule) → ตั้ง QuotationDays/PayType
- เลือกลูกค้า → ดึง CreditRule, VatType, Currency, พนักงานขาย, ที่อยู่/ข้อมูลภาษีมาเป็นค่าเริ่มต้น

## 4. วันหมดอายุ
`ExpireDate = OrderDate + (QuotationDays − 1)` เมื่อ QuotationDays > 0; ถ้า 0 → วันที่ปัจจุบัน (คำนวณใหม่เมื่อ OrderDate หรือ QuotationDays เปลี่ยน)

## 5. Validation (Verify)
1. ต้องมีเลขที่เอกสาร และไม่ซ้ำ (`CheckExist`: OrderCode + TableID, ไม่ยกเลิก/ไม่ลบ)
2. ต้องเลือกลูกค้า
3. ต้องเลือกรูปแบบภาษี (VatType)
4. รายการสินค้า: ต้องมีชื่อสินค้า + หน่วย; (ตรวจ SN/สต๊อกเฉพาะ SellOrders – **ไม่ใช้กับ Quotation**)
5. แก้ไขแล้วสินค้าเปลี่ยนราคา/จำนวนจากต้นทาง → เปิดหน้ายืนยัน (PRODUCTCHANGE) – ใช้เฉพาะเอกสารที่แปลงมา

## 6. ลำดับการบันทึก (OrderSDAO.SaveData – ใน 1 transaction)
1. New: `OrderID = MAX+1`; EmpID ว่าง → ผู้ใช้ปัจจุบัน; ตัดสินใจสถานะ (Approve ตั้งค่า)
2. `PayType = CASH` → `PayTotal = GrandTotal` มิฉะนั้น 0
3. INSERT/UPDATE `Orders` (Delete = soft delete `IsDelete=1`)
4. `UpdateLastID` (RunningFormat รีเซ็ตเลขตามรอบ) เฉพาะ New
5. บันทึก Note (หัว + สินค้า), FileAttach, Pledge, TaxOrder
6. `SaveProductList`: SEQ เรียง 1..n เฉพาะแถว IsShow=1 และไม่ลบ; แถวใหม่ → INSERT (ID = MAX+1), มี ID → UPDATE, ติ๊กลบ → `IsDelete=1`
   - Quotation **ไม่ตัด/จองสต๊อก** (UpdateStock มีผลเฉพาะเอกสารที่ใช้สต๊อก)
7. ถ้ามีเอกสารอ้างอิง (RefToOrderID) → อัปเดตสถานะต้นทาง; บันทึก Activity log

## 7. การแปลงเอกสาร (MakeOrder)
Quotation → **ใบสั่งขาย (SellOrders)** ด้วย `ModeConvert`: คัดลอกหัว + รายการสินค้า, ใบเสนอราคาต้นทางเปลี่ยนเป็น `Close`; ลบ/ยกเลิกใบสั่งขาย → ต้นทางกลับเป็น `Open`

## 8. พิมพ์
`modReport.PrintReportOrder(Quotation, id)` หลังบันทึกสำเร็จ (ถามผู้ใช้) – รายงาน RDLC/DevExpress เดิม ต้องออกแบบใหม่เป็น HTML/PDF

## 9. ข้อเสนอแผนทำงานในเว็บ
| Phase | ขอบเขต |
|---|---|
| 1 | Entity `Order`/`ProductListItem` + config, service (list/get/save/delete/gen code/คำนวณ), หน้า `/quotation` (list) + `/quotation/edit` (หัว, รายการสินค้า, ยอดรวม, หมายเหตุ, ไฟล์แนบ), ยกเลิก/ยกเลิกการยกเลิก, วันหมดอายุ |
| 2 | หมายเหตุใบเสนอราคา (QuotationRemark=76), โปรโมชั่น (Campaign) เป็น master/ตัวเลือก |
| 3 | พิมพ์ (หน้า print HTML) |
| 4 | แปลงเป็นใบสั่งขาย + Approve workflow |

ข้อควรระวัง: ชื่อคอลัมน์ `ShipingMethodeID`, `BillMedthodID` ต้องคงตามฐานข้อมูลเดิม; ไม่มี `dotnet` ใน container จึงยังไม่ได้ build – ต้องทดสอบฝั่งผู้ใช้
