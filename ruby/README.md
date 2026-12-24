# Copyblock for Ruby

Put Copyblock in front of Rails, Sinatra or another Rack app. A single middleware handles the visitor puzzle, selected pages and direct requests for their files.

## Requirements

- Ruby 3.2+ with Rack 3 and the standard JSON, URI, Timeout and Net::HTTP libraries
- One HTTPS origin serving the app at the domain root
- [Copyblock Host](../host.md) in the same network namespace as Ruby. Only the portable ZIP needs a separate ASP.NET Core 10 runtime.

## Start in Observe

1. Extract `dist/copyblock-ruby-0.1.0-preview.5.zip`. Copy `copyblock-ruby/copyblock.rb` into `lib/copyblock.rb` in your application, outside its public folder.
2. Follow the [Linux Host guide](../linux/README.md) or extract `dist/copyblock-host-0.1.0-preview.5.zip` into a private directory. Give Ruby and the Host the same private `COPYBLOCK_KEY`.
3. For the portable ZIP, run the following command in the Host directory.

```sh
dotnet Copyblock.Host.dll --mode Observe
```

Replace `https://studio.example` with your exact public HTTPS origin. Omit the final slash and include the port only for a nonstandard HTTPS port. Set the trusted server or proxy to preserve the public Host, original Origin and path, and ensure Rack sees `rack.url_scheme` as `https`. Keep port 7319 private.

## Rails

In the root `config.ru`, register the gate above `run Rails.application`. Keep your other boot settings, including any existing server hooks. Start your Rack server through this file.

```ruby
require_relative "config/environment"
require_relative "lib/copyblock"

use Copyblock::Gate, {
  origin: "https://studio.example",
  pages: ["/portfolio"],
  assets: ["/portfolio.json", "/originals"]
}

run Rails.application
```

This wraps the [Rails middleware stack](https://guides.rubyonrails.org/rails_on_rack.html). Include alternate formats, download routes and API endpoints that can return the same content. A reverse proxy that serves a file itself never enters Rails. Route protected files through the gate and retain existing authorisation.

## Sinatra

For a modular Sinatra application that defines `Studio < Sinatra::Base` in `app.rb`, use this `config.ru`.

```ruby
require_relative "app"
require_relative "lib/copyblock"

use Copyblock::Gate, {
  origin: "https://studio.example",
  pages: ["/portfolio"],
  assets: ["/originals"]
}

run Studio
```

Launch the app through `config.ru`, for example with `bundle exec puma config.ru` if your project already uses Puma. For another [Rack 3 application](https://rack.github.io/rack/3.2/SPEC_rdoc.html), replace `Studio` with your Rack application. Place the gate before caches, body parsers and static handlers.

## Choose the routes

| Setting | Behaviour |
| --- | --- |
| `pages` | Exact, case-sensitive page paths including the trailing slash variant. List each alias. |
| `assets` | A file, a data route or a folder with its descendants. Omit this setting if there are no dedicated assets. |
| `origin` | One HTTPS origin. The puzzle POST requires the same Origin header and, if supplied, same-origin fetch metadata. |

Select read-only pages. They accept GET and HEAD. The gate handles `POST /_copyblock/check` itself. Bypass CDN and server caches on selected paths and the form, then purge any old copies. Keep secrets out of URLs. The local service receives the request path and query.

Choose the [puzzle, crawler response and optional branding](../collective.md) in the Host environment. Symbol matching and HTTP 403 are the defaults. If you enable branding, include its landing path **and** every deeper protected page in `pages`. A route left out of the configuration continues to the app.

## Rollout and recovery

In Observe, open the portfolio and an unrelated public page. Both should load normally. Check the Host decisions for selected requests. When ready, restart the Host with `--mode Enforce` on staging. A fresh browser should see the puzzle on the portfolio. A direct protected file in a separate fresh session should return 403.

- **403 at the entrance** — Check the HTTPS scheme and Host seen by Rack. For form submissions check Origin as well.
- **503** — Check port 7319, the shared key and service availability. A failed decision withholds content even in Observe.
- **Rollback** — Return the Host to Observe to stop challenges. To remove the integration, undo the middleware and require lines, restart the Ruby application and then stop its dedicated Host. Restore the previous cache rules.
