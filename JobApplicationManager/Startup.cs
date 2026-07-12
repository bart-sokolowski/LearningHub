using JobApplicationManager.Components;
using JobApplicationManager.Data;
using JobApplicationManager.Models;
using JobApplicationManager.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace JobApplicationManager
{
    public class Startup
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _env;

        public Startup(IConfiguration configuration, IWebHostEnvironment env)
        {
            _configuration = configuration;
            _env = env;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

            services.AddRazorComponents()
                .AddInteractiveServerComponents();

            var connectionString = _configuration.GetConnectionString("DefaultConnection") ?? "Data Source=jobapps.db";

            // Also registers ApplicationDbContext itself as a scoped service
            services.AddDbContextFactory<ApplicationDbContext>(options =>
                options.UseSqlite(connectionString));

            // ── Authentication / Identity ──
            services.AddCascadingAuthenticationState();
            services.AddHttpContextAccessor();

            services.AddAuthentication(options =>
            {
                options.DefaultScheme = IdentityConstants.ApplicationScheme;
                options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            }).AddIdentityCookies();

            services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = false;
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireDigit = false;
            })
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddSignInManager()
                .AddDefaultTokenProviders();

            services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/account/login";
                options.AccessDeniedPath = "/account/login";
            });

            services.AddAuthorization();

            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddScoped<IApplicationsService, ApplicationsService>();
            services.AddScoped<IDocumentsService, DocumentsService>();
            services.AddScoped<IBusinessCardService, BusinessCardService>();
            services.AddHttpClient<IAiService, ClaudeAiService>();
            services.AddHttpClient<IContentAssistant, GeminiContentAssistant>();
            services.AddScoped<INotesService, NotesService>();
            services.AddScoped<ICategoryService, CategoryService>();
            services.AddScoped<ILinkedNotesService, LinkedNotesService>();
            services.AddScoped<IAiSettingsService, AiSettingsService>();
            services.AddScoped<IReviewService, ReviewService>();
            services.AddScoped<ToastService>();
            services.AddScoped<INotesPdfService, NotesPdfService>();
            services.AddHttpClient<IJobImportService, JobImportService>();
            services.AddScoped<IArticlesService, ArticlesService>();
            services.AddScoped<ConceptDraftService>();
            services.AddHttpClient("feeds", c =>
                c.DefaultRequestHeaders.UserAgent.ParseAdd("LearningHub/1.0 (personal RSS reader)"));  // Reddit rejects blank UAs
            services.AddHostedService<FeedIngestionService>();
        }

        public void Configure(WebApplication app)
        {
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.Database.Migrate();
            }

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error", createScopeForErrors: true);
                app.UseHsts();
            }

            app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseAntiforgery();

            app.MapPost("/account/logout", async (SignInManager<ApplicationUser> signInManager) =>
            {
                await signInManager.SignOutAsync();
                return Results.LocalRedirect("/account/login");
            });

            app.MapGet("/documents/download/{id:int}", async (
                int id,
                bool? download,
                System.Security.Claims.ClaimsPrincipal user,
                IDbContextFactory<ApplicationDbContext> factory,
                IWebHostEnvironment env) =>
            {
                var userId = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (userId == null) return Results.Unauthorized();

                await using var db = await factory.CreateDbContextAsync();
                var document = await db.Documents.AsNoTracking()
                    .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
                if (document == null) return Results.NotFound();

                var path = Path.Combine(env.ContentRootPath, "App_Data", "uploads", userId, document.StoredFileName);
                if (!File.Exists(path)) return Results.NotFound();

                // Inline lets PDFs/images preview in an iframe; ?download=true forces save
                return download == true
                    ? Results.File(path, document.ContentType, document.FileName)
                    : Results.File(path, document.ContentType);
            }).RequireAuthorization();

            app.MapGet("/events/{id:int}/ics", async (
                int id,
                System.Security.Claims.ClaimsPrincipal user,
                IDbContextFactory<ApplicationDbContext> factory) =>
            {
                var userId = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (userId == null) return Results.Unauthorized();

                await using var db = await factory.CreateDbContextAsync();
                var ev = await db.ScheduledEvents.AsNoTracking()
                    .Include(e => e.JobApplication)
                    .FirstOrDefaultAsync(e => e.Id == id && e.JobApplication!.UserId == userId);
                if (ev == null) return Results.NotFound();

                var start = ev.ScheduledFor;
                var end = start.AddHours(1);
                var location = ev.MeetingUrl ?? ev.Address ?? "";
                var summary = $"{ev.EventName} — {ev.JobApplication!.CompanyName}";

                var ics = string.Join("\r\n", new[]
                {
                    "BEGIN:VCALENDAR",
                    "VERSION:2.0",
                    "PRODID:-//JobTracker//EN",
                    "BEGIN:VEVENT",
                    $"UID:jobtracker-event-{ev.Id}@jobtracker",
                    $"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}",
                    $"DTSTART:{start:yyyyMMddTHHmmss}",
                    $"DTEND:{end:yyyyMMddTHHmmss}",
                    $"SUMMARY:{summary.Replace(",", "\\,")}",
                    $"LOCATION:{location.Replace(",", "\\,")}",
                    "END:VEVENT",
                    "END:VCALENDAR"
                });

                return Results.File(System.Text.Encoding.UTF8.GetBytes(ics),
                    "text/calendar", $"event-{ev.Id}.ics");
            }).RequireAuthorization();

            // Anonymous iCal subscribe feed: the token is the secret. All of the
            // user's scheduled events in one VCALENDAR, refreshed by the calendar app.
            app.MapGet("/calendar/{token}.ics", async (
                string token,
                IDbContextFactory<ApplicationDbContext> factory) =>
            {
                if (string.IsNullOrWhiteSpace(token) || token.Length < 20) return Results.NotFound();

                await using var db = await factory.CreateDbContextAsync();
                var feedUser = await db.Users.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.CalendarToken == token);
                if (feedUser == null) return Results.NotFound();

                var events = await db.ScheduledEvents.AsNoTracking()
                    .Include(e => e.JobApplication)
                    .Where(e => e.JobApplication!.UserId == feedUser.Id)
                    .OrderBy(e => e.ScheduledFor)
                    .ToListAsync();

                var lines = new List<string>
                {
                    "BEGIN:VCALENDAR",
                    "VERSION:2.0",
                    "PRODID:-//JobTracker//EN",
                    "X-WR-CALNAME:JobTracker",
                };
                foreach (var ev in events)
                {
                    lines.AddRange(new[]
                    {
                        "BEGIN:VEVENT",
                        $"UID:jobtracker-event-{ev.Id}@jobtracker",
                        $"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}",
                        $"DTSTART:{ev.ScheduledFor:yyyyMMddTHHmmss}",
                        $"DTEND:{ev.ScheduledFor.AddHours(1):yyyyMMddTHHmmss}",
                        $"SUMMARY:{$"{ev.EventName} — {ev.JobApplication!.CompanyName}".Replace(",", "\\,")}",
                        $"LOCATION:{(ev.MeetingUrl ?? ev.Address ?? "").Replace(",", "\\,")}",
                        "END:VEVENT"
                    });
                }
                lines.Add("END:VCALENDAR");

                return Results.File(System.Text.Encoding.UTF8.GetBytes(string.Join("\r\n", lines)),
                    "text/calendar", "jobtracker.ics");
            });

            // Anonymous, like the public profile page itself — only exposed for live public profiles.
            app.MapGet("/u/{slug}/vcard", async (
                string slug,
                HttpContext ctx,
                IDbContextFactory<ApplicationDbContext> factory,
                IBusinessCardService cards) =>
            {
                await using var db = await factory.CreateDbContextAsync();
                var profileUser = await db.Users.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.PublicSlug == slug && u.IsPublicProfile);
                if (profileUser == null) return Results.NotFound();

                var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
                var vcf = cards.GenerateVCard(profileUser, baseUrl);
                var fileName = $"{(profileUser.DisplayName ?? "contact").Replace(' ', '-')}.vcf";
                return Results.File(System.Text.Encoding.UTF8.GetBytes(vcf), "text/vcard", fileName);
            });

            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode();

        }
    }
}
