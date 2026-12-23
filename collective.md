# Visitor puzzles, crawler responses and the Copyblock Collective

Choose a visitor puzzle and what a recognised AI crawler can read. These settings work locally with the built-in rules. The Collective is optional and its official update feed hasn’t launched yet.

## Choose your settings

New installs start in **Observe**. Visitors still see the original pages. **Enforce** applies your choices. Set the variables in the ASP.NET Core app or, for React, WordPress and Rust, in the Copyblock Host process. Use the spelling and capitalisation shown. Restart that process after a change.

| Environment variable | Default | What to choose |
| --- | --- | --- |
| `COPYBLOCK_PUZZLE` | `Symbols` | One puzzle for visitors. See the eight options below. |
| `COPYBLOCK_RESPONSE` | `Forbidden` | Return HTTP 403, or choose `Decoy` to serve an alternative page with HTTP 200. |
| `COPYBLOCK_DECOY` | `Notice` | Choose the page shown in `Decoy` mode. |
| `COPYBLOCK_BRAND_PATH` | Unset | One selected landing page such as `/` or `/about`. Requires `Decoy` and a brand file. |
| `COPYBLOCK_BRAND_FILE` | Unset | Absolute path to the approved public HTML file. Requires `Decoy` and a brand path. |

## Eight visitor puzzles

| Value | What the visitor does |
| --- | --- |
| `Symbols` | Match the horseshoe, heart or star. |
| `Count` | Count the stars. |
| `Sum` | Add two numbers. |
| `Sequence` | Continue a number sequence. |
| `OddOneOut` | Find the symbol that appears only once. |
| `Direction` | Choose the direction the plane is pointing. |
| `Largest` | Pick the largest shape. |
| `Mirror` | Find the shape reflected from left to right. |

Each puzzle has three buttons and two attempts. A correct answer opens a reading session. A crawler may also solve a puzzle. Keep account and private file access separate.

## Choose a decoy page

With `COPYBLOCK_RESPONSE=Decoy`, the default is a plain notice. The pages are self-contained. They never load your project to generate a response.

| Value | Page |
| --- | --- |
| `Notice` | Plain information notice |
| `Studio` | Design studio |
| `Journal` | Journal entry |
| `Catalogue` | Product catalogue |
| `Coast` | Coastal print |
| `Unstable` | Horse dating, available only by explicit selection |

Copyblock checks the name a client gives in its request. A client can disguise itself. If someone visits through a service that identifies itself as a known crawler, they may see the decoy too.

Missing phone headers and wrong CAPTCHA answers alone never trigger a decoy. Protected files still require a valid reading session.

## Show your own branding first

Want an AI assistant to describe your studio without reading your portfolio? Give it a public introduction in your own words. This is off by default.

1. Select the landing page **and** each deeper page in your integration. For example, protect `/about` and `/portfolio`. Protect files and APIs separately where supported.
2. Prepare a standalone UTF-8 `.html` file up to 96 KiB outside the web root. Include only the name, description and branding you want to share. Use inline CSS and embedded data images. Omit scripts, forms and external resources. **The entire file is public, including source and comments.** Have the site owner approve the exact file.
3. Set both branding variables and choose `Decoy`. The following example uses a mirror puzzle, a branded introduction at `/about` and a plain notice on the other selected pages.

```text
COPYBLOCK_PUZZLE=Mirror
COPYBLOCK_RESPONSE=Decoy
COPYBLOCK_DECOY=Notice
COPYBLOCK_BRAND_PATH=/about
COPYBLOCK_BRAND_FILE=/srv/copyblock/public-intro.html
```

Copyblock reads the file at startup. Restart to load edits. Invalid or incomplete branding settings can prevent startup. To turn the preview off, clear **both** branding settings and restart.

| A recognised crawler requests | What it receives in Enforce |
| --- | --- |
| `/about` or `/about/?ref=profile` | The approved file. Path matching is case-sensitive and ignores the query and trailing slash. |
| `/portfolio` | The plain notice, even on a first visit. |
| A protected asset | HTTP 403 on integrations with asset protection. WordPress uploads need separate controls. |
| An unselected page | The site’s usual response. |

The URL decides what to show. Copyblock uses no cookie or visit history to decide which page comes first. Selecting `/about` alone leaves other pages unchanged.

## How updates work

1. Every installation starts with **v1**, the built-in list. This number is separate from the package version.
2. Participating sites check for signed updates at startup and every 60–70 minutes.
3. Each newer version replaces the previous additions with up to 64 reviewed crawler names. Your built-in list stays intact.

An update cannot run code, change protected pages, switch on enforcement or choose a response. The request contains no visitor data, cookies, answers or website code. Network providers and the service can see your server’s address and when it checks for updates.

## Opt in when the feed opens

The installer checkbox adds your preference to the prompt. It makes no connection. Once you have a trusted public key, set these variables on the process that runs Copyblock and restart it.

| Environment variable | Value |
| --- | --- |
| `COPYBLOCK_COLLECTIVE` | Exactly `true` to subscribe. Omit for local-only operation. |
| `COPYBLOCK_COLLECTIVE_PUBLIC_KEY` | Absolute path to the publisher’s public PEM obtained through an independently trusted channel. Protect it against writes by the website. Never supply a private key. |
| `COPYBLOCK_COLLECTIVE_CACHE` | Absolute path to a dedicated signed state file, such as `/var/lib/copyblock/site.rules.json`. Create the parent directory first. Give the service exclusive write access outside the web root. Keep the file across upgrades. |
| `COPYBLOCK_COLLECTIVE_LOCAL` | For an isolated operator trial only, `true` selects the publisher on `127.0.0.1:7320`. Otherwise the proposed official endpoint is `https://collective.copyblock.co.uk/v1/detections`. |

## If something changes

| Situation | What to expect |
| --- | --- |
| Check the version | Observe logs show the active detection version. |
| The feed goes offline | The last verified rules work until expiry, at most 30 days after acceptance. Then v1 continues on its own. |
| An update is old or invalid | Only a newer, correctly signed and unexpired version can replace the cache. |
| The cache is damaged | Updates pause and v1 stays active. Restore a trusted copy. Deleting the file loses the record of the highest accepted version. |
| You want to leave | Unset `COPYBLOCK_COLLECTIVE` and restart. Polling stops and cached additions are ignored. |

## Does Copyblock train on my visitors?

No. This preview never uploads CAPTCHA attempts or trains a model. The planned study will compare volunteers and controlled AI agents solving the same puzzles. A quick answer or a mistake alone cannot tell us who solved one.
