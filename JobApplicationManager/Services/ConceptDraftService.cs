namespace JobApplicationManager.Services
{
    // Scoped carrier for "Promote to Concept" / "Save as Concept": set draft, navigate to /notes?draft=1,
    // NoteDashboard consumes and clears it. Circuit-scoped state — intentionally not persisted.
    public class ConceptDraftService
    {
        public string? Title { get; private set; }
        public string? Summary { get; private set; }
        public string? BodyHtml { get; private set; }
        public bool HasDraft => Title is not null;

        public void Set(string title, string? summary, string? bodyHtml)
        {
            Title = title;
            Summary = summary;
            BodyHtml = bodyHtml;
        }

        public void Clear() { Title = null; Summary = null; BodyHtml = null; }
    }
}
