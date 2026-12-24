# Copyblock Host for Linux

Use Node.js 22 or later to download a self-contained Linux Host archive from [Copyblock releases](https://github.com/SamPotts1996/Copyblock/releases). Run the [Preview 5 helper](https://www.npmjs.com/package/@copyblock/linux-host/v/0.1.0-preview.5) from a private folder outside your website. It leaves your project's dependencies unchanged.

```sh
npx @copyblock/linux-host@0.1.0-preview.5 download
```

On Linux the command selects x64 or ARM64 and detects glibc or musl. It saves the archive in the current directory. To download for another machine, choose `linux-x64`, `linux-arm64`, `linux-musl-x64` or `linux-musl-arm64`.

```sh
npx @copyblock/linux-host@0.1.0-preview.5 download --target linux-musl-arm64 --output ./downloads
```

The command checks the archive against the SHA-256 bundled with this package. It needs a filesystem that supports hard links. It keeps existing files intact and leaves extraction and setup to you. Follow the [Linux guide](https://github.com/SamPotts1996/Copyblock/blob/main/linux/README.md) to start the Host and connect your site.
