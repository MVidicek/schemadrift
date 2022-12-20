using SchemaDrift.Core.Comparison;
using SchemaDrift.Core.Introspection;
using SchemaDrift.Core.Migration;
using SchemaDrift.Core.Reports;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddScoped<SchemaDiffer>();
builder.Services.AddScoped<JsonReportGenerator>();
builder.Services.AddScoped<HtmlReportGenerator>();
builder.Services.AddScoped<MarkdownReportGenerator>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

app.Run();
