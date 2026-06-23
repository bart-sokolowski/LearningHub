namespace JobApplicationManager.Services
{
    public interface INotesPdfService
    {
        Task<byte[]> GenerateSummaryPdfAsync();
    }
}
