using Copyblock.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.UseHttpsRedirection();
app.UseCopyblock(options =>
{
    options.Page("/portfolio");
    options.Assets("/originals");
    options.Mode = builder.Configuration["mode"] switch
    {
        null or "Observe" => CopyblockMode.Observe,
        "Enforce" => CopyblockMode.Enforce,
        _ => throw new ArgumentException("Choose Observe or Enforce.")
    };
});
app.MapGet("/", () => Results.Content("""
    <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
    <title>Studio</title><h1>Studio</h1><a href="/portfolio">View portfolio</a>
    """, "text/html"));
app.MapGet("/portfolio", () => Results.Content("""
    <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
    <title>Portfolio</title><h1>Portfolio</h1><img src="/originals/tide.svg" alt="Black wave below a red sun" width="320">
    """, "text/html"));
app.MapGet("/originals/tide.svg", () => Results.Content("""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 320 200">
    <rect width="320" height="200" fill="#fff8e9"/><circle cx="200" cy="80" r="49" fill="#ea2028"/>
    <path d="M0 94Q70 30 170 114T320 96V200H0" fill="#191819"/></svg>
    """, "image/svg+xml"));
app.Run();
