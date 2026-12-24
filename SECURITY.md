# Protecting a site that runs Copyblock

Copyblock runs on the server. Treat changes to its code, dependencies and installation instructions with the same care as a change to your application.

## Before installation

1. Choose a specific release from [SamPotts1996/Copyblock](https://github.com/SamPotts1996/Copyblock/releases). Match the AI kit to the SHA-256 in the tagged agent instructions. Check each package against the kit’s checksum list. Stop on any mismatch. Checksums from the same source cannot establish that an account or build system is trustworthy.
2. Give an installer a local working copy and a small set of routes. Keep production credentials, customer records, signing keys and deployment permissions out of that environment. Review the changes and lockfiles before merging.
3. Use only the components your site needs. The base packages do not need a publisher or access to your repository in production. The release build checks the NuGet file lists and dependency chain, and checks the npm files against the packaged sources. It rejects npm lifecycle scripts in the adapter. Review third-party dependencies separately.

## At runtime

- **ASP.NET Core** runs the middleware inside your application. It shares your app’s permissions. Run the app with only the permissions it needs. Keep existing sign-in and authorisation checks on protected data. A CAPTCHA pass only controls a reading session.
- **Other adapters** use a loopback Host. Run it under a dedicated low-privilege account. Keep its port private, use a different secret for each installation and keep that secret out of browser bundles, logs and source control. Do not give the Host access to your database or deployment credentials.
- **Branding** uses a standalone file you explicitly approve. Keep it separate from uploads and templates. Anyone who can read the response can save its entire contents.
- **Rule updates** are optional and off by default. The client checks signatures, version, expiry and the permitted list of crawler names. It cannot install software through that list. Obtain the public verification key independently. Keep it read-only to the service and give the service write access only to a separate cache directory. Never put the signing key on a customer site.

## If something looks wrong

Stop the rollout. Retain release identifiers and logs without cookies, secrets or personal data. Disable optional updates and restart if rules are in question. If a package may have been compromised, isolate the service, restore a known-good build and rotate any credentials that process could access. Keep sensitive routes protected while investigating.

For a private report, use the contact route at [sampotts.co.uk](https://sampotts.co.uk). Include the package version, affected integration and observed behaviour. Keep exploit details, site data and credentials out of public issues.
