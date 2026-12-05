namespace CompanyCRM.Application.Modules.Billing.Interfaces;


public interface IAccountingExportService
{
    Task<(byte[] FileBytes, string ContentType, string FileName)> ExportInvoicesAsync(
        AccountingExportRequestDto request,
        CancellationToken ct = default);
}
