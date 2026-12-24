# Copyblock for ASP.NET Core

Protect a page and its files inside your ASP.NET Core app. Both the request checks and the visitor puzzle run in your existing process.

## Requirements

- ASP.NET Core 10, including server-hosted Blazor
- One app process serving HTTPS at the domain root
- The [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) to run the sample

You don't need a separate service or a key.

## Quick start

From the extracted preview folder, trust the local development certificate and start the sample. If port 7291 is busy, change it in both commands and the browser URL.

```sh
dotnet dev-certs https --trust
dotnet run --project dotnet/Sample -- --urls https://localhost:7291 --mode Observe
```

Open [the studio](https://localhost:7291/) and select **View portfolio**. In **Observe**, the drawing loads immediately. The console shows decisions for both the page and the image.

Stop the sample and restart it in **Enforce**.

```sh
dotnet run --project dotnet/Sample -- --urls https://localhost:7291 --mode Enforce
```

| Open in a fresh session | Expected result |
| --- | --- |
| `/` | The home page opens immediately. |
| `/portfolio` | Match a symbol to see the drawing. |
| `/originals/tide.svg` | Without a pass, the image returns 403. |

## Add the packages

From the modular preview, copy all three matching `.nupkg` files from `dist/` into a private local feed. From your web project, add a single reference using the absolute path to that feed.

```sh
dotnet add package Copyblock.AspNetCore --version 0.1.0-preview.5 --source "/absolute/path/to/copyblock-feed"
```

NuGet also resolves `Copyblock.Engine` and `Copyblock.Captcha`. For repeatable restores on other machines, add the feed to the project's existing NuGet configuration and map all three names to it. Keep the feed outside public directories and exclude it from deployment. Preview 4 remains a separate two-package release.

## Choose the routes

In `Program.cs`, place `UseCopyblock` after trusted proxy handling and HTTPS redirection. It must run **before** any cache, static file handler or endpoint that serves protected content. See [middleware ordering](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/middleware/?view=aspnetcore-10.0).

```csharp
using Copyblock.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.UseHttpsRedirection();
app.UseCopyblock(options =>
{
    options.Page("/portfolio");
    options.Assets("/originals");
    options.Mode = CopyblockMode.Observe;
});
app.UseStaticFiles();
// Keep the application's existing routes here.
app.Run();
```

| Setting | Behaviour |
| --- | --- |
| `Page("/portfolio")` | One exact page, including a trailing slash. Add each alias explicitly. `Page("/")` selects just the home page. |
| `Assets("/originals")` | This folder and descendants, including direct files. An unapproved request receives 403 without a form. |
| `Mode` | Defaults to `Observe`. Set `CopyblockMode.Enforce` to show the check and withhold protected responses. |
| `Puzzle` | Defaults to `PuzzleKind.Symbols`. Choose any of the eight puzzles in `Copyblock.Captcha`. |
| `OnDetection` | Set `DetectionResponse.Forbidden` or `DetectionResponse.Decoy` in code, or configure `COPYBLOCK_RESPONSE` in the process environment. Defaults to HTTP 403. |
| `Decoy` | Defaults to `DecoyTemplate.Notice`. Used only with `DetectionResponse.Decoy`. |
| `BrandPath` and `BrandFile` | Optional pair. Choose one selected page and an approved standalone HTML file for recognised crawlers in Decoy mode. |

- Choose at least one page outside your asset folders. Paths are case-insensitive. Omit wildcards, queries and fragments.
- Selected routes accept only GET and HEAD. Reserve `POST /_copyblock/check` for the form.

## Show your brand on one page

For example, a studio wants AI assistants to describe its services from `/about` without reading `/portfolio`. After the owner approves the introduction, replace the earlier `UseCopyblock` block with this one. Import `Copyblock.Captcha` alongside `Copyblock.AspNetCore`.

```csharp
app.UseCopyblock(options =>
{
    options.Mode = CopyblockMode.Observe;
    options.Page("/about");
    options.Page("/portfolio");
    options.Assets("/originals");
    options.Puzzle = PuzzleKind.Mirror;
    options.OnDetection = DetectionResponse.Decoy;
    options.Decoy = DecoyTemplate.Notice;
    options.BrandPath = "/about";
    options.BrandFile = "/srv/copyblock/public-intro.html";
});
```

Use an absolute path on your server. Keep the standalone file outside the web root. Its entire contents are public. In Enforce, known crawlers receive that file at `/about`, a notice at `/portfolio` and HTTP 403 for protected originals. Unselected routes keep their existing behaviour. [See file requirements, environment variables and all choices](../collective.md).

## Blazor and alternate routes

Blazor can change pages without requesting new HTML. Where appropriate, use a normal link with `data-enhance-nav="false"` to load the document. Guard the server endpoints that supply the data too.

Check whether client-side assemblies, prerendered data or public JavaScript already contain the text. Leave framework assets, sign-in, webhooks and connection endpoints outside these rules. Keep your existing account controls.

## Roll back

Switch to `CopyblockMode.Observe` to stop showing challenges. To restore the previous HTTP methods and caching behaviour, remove `UseCopyblock` and redeploy. Remove the package reference and local NuGet source when no longer needed. Restarting the app clears reading sessions.
