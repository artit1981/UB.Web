using UB.Web.Data.Entities;
using CustomerEntity = UB.Web.Data.Entities.Customer;
using VatTypeEntity = UB.Web.Data.Entities.VatType;
using CurrencyEntity = UB.Web.Data.Entities.Currency;
using UB.Web.Models.Customer;
using UB.Web.Models.Quotation;

namespace UB.Web.Services.Quotation;

/// <summary>Contract shared by the Orders-table documents (Quotation, Sales order, ...).</summary>
public interface IQuotationService
{
    Task<(IReadOnlyList<QuotationListRow> Items, int TotalCount)> GetPageAsync(string? searchText, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<OrderHeader?> GetByIdAsync(long orderId, CancellationToken ct = default);
    Task<QuotationPrintModel?> GetPrintAsync(long orderId, CancellationToken ct = default);
    Task<string?> GetNextCodeAsync(CancellationToken ct = default);
    /// <summary>Income types for the withholding-tax lines (master TaxType).</summary>
    Task<IReadOnlyList<CustomerLookupOption>> GetTaxTypesAsync(CancellationToken ct = default);
    Task<string?> GetNextTaxNumberAsync(CancellationToken ct = default);
    /// <summary>Legacy MakeOrder: prefill a new document from a source document (TableID of the source).</summary>
    Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default);
    Task<long> SaveAsync(OrderHeader order, CancellationToken ct = default);
    Task DeleteAsync(long orderId, CancellationToken ct = default);
    /// <summary>Approver rejected the document (legacy ModeNotApprove): released like a delete, status NotApprove.</summary>
    Task NotApproveAsync(long orderId, CancellationToken ct = default);

    Task<IReadOnlyList<QuotationProductOption>> SearchProductsAsync(string? text, long customerId = 0, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetLocationOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetUnitOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<VatTypeEntity>> GetVatTypesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CurrencyEntity>> GetCurrenciesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetSaleOptionsAsync(CancellationToken ct = default);
    Task<CustomerEntity?> GetCustomerDefaultsAsync(long customerId, CancellationToken ct = default);

    /// <summary>Legacy frmOrderS.Calculation (sum lines, discount, VAT E/I/N, grand total).</summary>
    void Calculate(OrderHeader order, VatTypeEntity? vat);
}

public interface IQuotation2Service : IQuotationService { }

public interface ISalesOrderService : IQuotationService { }

public interface IReserveService : IQuotationService { }

/// <summary>Bill (legacy MasterType.Bill = 44): lists invoices / delivery notes instead of products.</summary>
public interface IBillService : IQuotationService
{
    Task<IReadOnlyList<BillLine>> FindBillableAsync(long customerId, DateTime from, DateTime to, long tableId, CancellationToken ct = default);
    Task<long> SaveBillAsync(OrderHeader bill, CancellationToken ct = default);
    /// <summary>Lines for the given documents at their full amount (used by Import Online Sales).</summary>
    Task<IReadOnlyList<BillLine>> GetBillLinesAsync(IEnumerable<long> orderIds, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetBankOptionsAsync(CancellationToken ct = default);
}

public interface IReceiptService : IBillService { }
public interface IReceiptBuyService : IBillService { }
public interface IReceiptCutService : IBillService { }

public interface IAddCreditService : IQuotationService { }

public interface IReduceCreditService : IQuotationService { }

public interface IPurchaseOrderService : IQuotationService { }

public interface IStockInService : IQuotationService { }
public interface IAddCreditBuyService : IQuotationService { }
public interface IReduceCreditBuyService : IQuotationService { }
public interface IAssetService : IQuotationService { }
public interface ICancelPoService : IQuotationService { }
public interface IClaimService : IQuotationService { }
public interface IExposeService : IQuotationService { }
public interface IClaimOutService : IQuotationService { }
public interface IClaimResultService : IQuotationService { }
public interface IClaimReturnService : IQuotationService { }
public interface IInvoiceBuyService : IQuotationService { }
public interface IShipingBuyService : IQuotationService { }

public interface IInvoiceService : IQuotationService { }

public interface IShipingService : IQuotationService { }
public interface IBorrowService : IQuotationService { }
public interface IInvoiceOnlineService : IQuotationService { }
public interface IInvoiceAbbService : IQuotationService { }
