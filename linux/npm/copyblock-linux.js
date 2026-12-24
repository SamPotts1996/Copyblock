#!/usr/bin/env node
import { createHash } from 'node:crypto'
import { createWriteStream, lstatSync } from 'node:fs'
import { link, mkdir, mkdtemp, readFile, rm } from 'node:fs/promises'
import { join, resolve } from 'node:path'
import { pipeline } from 'node:stream/promises'
import { parseArgs } from 'node:util'
import pkg from './package.json' with { type: 'json' }

const targets = ['linux-x64', 'linux-arm64', 'linux-musl-x64', 'linux-musl-arm64']
const usage = `copyblock-linux download [--target ${targets.join('|')}] [--output DIR]`

function localTarget() {
  if (process.platform !== 'linux' || !['x64', 'arm64'].includes(process.arch)) {
    throw new Error('Specify the destination server with --target.\n' + usage)
  }
  const glibc = process.report.getReport().header.glibcVersionRuntime
  return `${glibc ? 'linux' : 'linux-musl'}-${process.arch}`
}

async function download(target, directory) {
  if (!targets.includes(target)) throw new Error(usage)
  const name = `copyblock-host-${pkg.version}-${target}.tar.gz`
  const destination = resolve(directory, name)
  if (lstatSync(destination, { throwIfNoEntry: false })) throw new Error(`Already exists at ${destination}`)
  const pins = await readFile(new URL('./SHA256SUMS.txt', import.meta.url), 'utf8')
  const pin = pins.split(/\r?\n/).find(line => line.endsWith('  ' + name))?.split(' ')[0]
  if (!/^[a-f0-9]{64}$/.test(pin)) throw new Error(`Missing SHA-256 for ${name}`)

  const url = `https://github.com/SamPotts1996/Copyblock/releases/download/v${pkg.version}/${name}`
  const response = await fetch(url, { signal: AbortSignal.timeout(300_000) })
  if (!response.ok || !response.body) throw new Error(`Download failed (HTTP ${response.status}) for ${name}`)

  await mkdir(directory, { recursive: true })
  const temporary = await mkdtemp(join(directory, '.copyblock-'))
  const file = join(temporary, name)
  try {
    const hash = createHash('sha256')
    let size = 0
    await pipeline(response.body, async function* (chunks) {
      for await (const chunk of chunks) {
        size += chunk.byteLength
        if (size > 64 * 1024 * 1024) throw new Error('Archive exceeds the 64 MiB limit for this release')
        hash.update(chunk)
        yield chunk
      }
    }, createWriteStream(file, { flags: 'wx' }))
    if (hash.digest('hex') !== pin) throw new Error(`SHA-256 mismatch for ${name}`)

    // Expose only a verified file. A hard link fails if the destination already exists.
    await link(file, destination)
    console.log(`Verified SHA-256 and saved ${destination}`)
  } finally {
    await rm(temporary, { recursive: true, force: true })
  }
}

try {
  const { positionals, values } = parseArgs({
    allowPositionals: true,
    options: {
      target: { type: 'string' },
      output: { type: 'string', default: '.' },
      help: { type: 'boolean', short: 'h' }
    }
  })
  if (values.help) console.log(usage)
  else if (positionals.length !== 1 || positionals[0] !== 'download' || !values.output) throw new Error(usage)
  else await download(values.target ?? localTarget(), values.output)
} catch (error) {
  console.error(error.code === 'EEXIST' ? `Already exists at ${error.dest ?? error.path}` : error.message)
  process.exitCode = 1
}
