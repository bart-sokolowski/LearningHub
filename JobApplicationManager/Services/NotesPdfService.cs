using JobApplicationManager.Models.LearningHub;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace JobApplicationManager.Services
{
    public class NotesPdfService : INotesPdfService
    {
        private readonly INotesService _notesService;
        private readonly ILinkedNotesService _linkedNotesService;

        public NotesPdfService(INotesService notesService, ILinkedNotesService linkedNotesService)
        {
            _notesService = notesService;
            _linkedNotesService = linkedNotesService;
        }

        public async Task<byte[]> GenerateSummaryPdfAsync()
        {
            var allNotes = (await _notesService.GetAllAsync()).OrderBy(n => n.CreatedDateTime).ToList();

            // Build parent->children map
            var childrenMap = new Dictionary<Guid, List<Note>>();
            foreach (var note in allNotes)
            {
                var links = await _linkedNotesService.GetByNoteAsync(note.Id);
                var linkedNotes = new List<Note>();
                foreach (var link in links)
                {
                    var otherId = link.SourceNoteId == note.Id ? link.TargetNoteId : link.SourceNoteId;
                    var other = allNotes.FirstOrDefault(n => n.Id == otherId);
                    if (other != null)
                        linkedNotes.Add(other);
                }
                childrenMap[note.Id] = linkedNotes.OrderBy(n => n.CreatedDateTime).ToList();
            }

            // Walk notes in creation order, grouping linked notes after their parent
            var visited = new HashSet<Guid>();
            var ordered = new List<(Note Note, Note? Parent)>();

            foreach (var note in allNotes)
            {
                if (visited.Contains(note.Id)) continue;
                visited.Add(note.Id);
                ordered.Add((note, null));

                foreach (var child in childrenMap[note.Id])
                {
                    if (visited.Contains(child.Id)) continue;
                    visited.Add(child.Id);
                    ordered.Add((child, note));
                }
            }

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.MarginHorizontal(40);
                    page.MarginVertical(35);

                    page.Header().Column(col =>
                    {
                        col.Item().Text("Notes Summary").Bold().FontSize(20).FontColor(Colors.Grey.Darken3);
                        col.Item().Text($"Generated on {DateTime.Now:MMMM dd, yyyy}").FontSize(10).FontColor(Colors.Grey.Medium);
                        col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                    });

                    page.Content().PaddingTop(10).Column(col =>
                    {
                        for (int i = 0; i < ordered.Count; i++)
                        {
                            var (note, parent) = ordered[i];
                            var isLinked = parent != null;
                            var index = i; // capture for closure

                            col.Item().Column(noteCol =>
                            {
                                // Separator between notes (not before the first one)
                                if (index > 0 && !isLinked)
                                {
                                    noteCol.Item().PaddingVertical(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                                }

                                if (isLinked)
                                {
                                    // Indented linked note
                                    noteCol.Item().PaddingLeft(24).PaddingTop(6).Column(linked =>
                                    {
                                        linked.Item().Text(text =>
                                        {
                                            text.Span("Linked to: ").FontSize(9).FontColor(Colors.Grey.Medium).Italic();
                                            text.Span(parent!.Title).FontSize(9).FontColor(Colors.Grey.Darken1).Italic();
                                        });
                                        linked.Item().PaddingTop(2).Text(note.Title).Bold().FontSize(12).FontColor(Colors.Grey.Darken3);
                                        linked.Item().Text(text =>
                                        {
                                            if (note.Category != null)
                                            {
                                                text.Span(note.Category.CategoryName).FontSize(9).FontColor(Colors.Blue.Medium);
                                                text.Span("  |  ").FontSize(9).FontColor(Colors.Grey.Lighten1);
                                            }
                                            text.Span(note.CreatedDateTime.ToLocalTime().ToString("MMM dd, yyyy h:mm tt")).FontSize(9).FontColor(Colors.Grey.Medium);
                                        });
                                        if (!string.IsNullOrWhiteSpace(note.Description))
                                        {
                                            linked.Item().PaddingTop(4).Text(HtmlText.ToPlainText(note.Description)).FontSize(10).FontColor(Colors.Grey.Darken2).LineHeight(1.5f);
                                        }
                                    });
                                }
                                else
                                {
                                    // Top-level note
                                    noteCol.Item().PaddingTop(6).Text(note.Title).Bold().FontSize(14).FontColor(Colors.Grey.Darken3);
                                    noteCol.Item().Text(text =>
                                    {
                                        if (note.Category != null)
                                        {
                                            text.Span(note.Category.CategoryName).FontSize(10).FontColor(Colors.Blue.Medium);
                                            text.Span("  |  ").FontSize(10).FontColor(Colors.Grey.Lighten1);
                                        }
                                        text.Span(note.CreatedDateTime.ToLocalTime().ToString("MMM dd, yyyy h:mm tt")).FontSize(10).FontColor(Colors.Grey.Medium);
                                    });
                                    if (!string.IsNullOrWhiteSpace(note.Description))
                                    {
                                        noteCol.Item().PaddingTop(4).Text(HtmlText.ToPlainText(note.Description)).FontSize(11).FontColor(Colors.Grey.Darken2).LineHeight(1.5f);
                                    }
                                }
                            });
                        }
                    });

                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.Span("Page ").FontSize(9).FontColor(Colors.Grey.Medium);
                        text.CurrentPageNumber().FontSize(9).FontColor(Colors.Grey.Medium);
                        text.Span(" of ").FontSize(9).FontColor(Colors.Grey.Medium);
                        text.TotalPages().FontSize(9).FontColor(Colors.Grey.Medium);
                    });
                });
            });

            return document.GeneratePdf();
        }
    }
}
