#!/bin/sh
set +x
set -eu
PATH=/usr/sbin:/usr/bin:/sbin:/bin
export PATH
umask 077

fail() { printf '%s\n' "$1" >&2; exit 1; }
[ "$(id -u)" = 0 ] || fail 'Run with sudo sh ./install-systemd.sh'
CDPATH= cd -P "$(dirname -- "$0")"
base=/opt/copyblock-host
conf=/etc/copyblock-host
unit=/etc/systemd/system/copyblock-host.service
[ -d /etc/systemd/system ] || fail 'This installer requires systemd.'
[ -f ./app/Copyblock.Host ] && [ -f ./copyblock-host.service ] || fail 'Extract the entire archive first.'
special=$(find ./app ./copyblock-host.service ! -type d ! -type f -print -quit)
[ -z "$special" ] || fail 'Unexpected links or special files in the release.'
for path in "$base" "$base/app" "$conf" "$conf/host.env" "$unit"; do
    [ ! -L "$path" ] || fail "Refusing to install through symlink $path"
done
if [ -e "$base/app" ] && [ ! -f "$base/app/Copyblock.Host" ]; then
    fail "Refusing to replace an unknown directory at $base/app"
fi

install -d -o root -g root -m 0755 "$base"
exec 9<"$base"
flock -n 9 || fail 'Check that flock is installed and no other Copyblock installer is running.'
install -d -o root -g root -m 0700 "$conf"
stage=$(mktemp -d "$base/.install.XXXXXXXX")
cleanup() {
    if [ -d "$stage/previous" ] && [ ! -e "$base/app" ]; then
        mv "$stage/previous" "$base/app" || return 1
    fi
    rm -rf -- "$stage"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM
cp -R ./app "$stage/app"
find "$stage/app" -type d -exec chmod 0755 {} +
find "$stage/app" -type f -exec chmod 0644 {} +
chmod 0755 "$stage/app/Copyblock.Host"
if [ -f "$stage/app/createdump" ]; then chmod 0755 "$stage/app/createdump"; fi

if [ ! -e "$conf/host.env" ]; then
    key=$(od -An -v -N32 -tx1 /dev/urandom | tr -d ' \n')
    [ "${#key}" = 64 ] || fail 'Unable to generate the local key.'
    printf 'COPYBLOCK_KEY=%s\nCOPYBLOCK_MODE=Observe\n' "$key" > "$stage/host.env"
    unset key
    install -o root -g root -m 0600 "$stage/host.env" "$conf/host.env"
else
    [ -f "$conf/host.env" ] || fail 'Expected a regular host.env file.'
    chown root:root "$conf/host.env"
    chmod 0600 "$conf/host.env"
fi
install -o root -g root -m 0644 ./copyblock-host.service "$unit"
if [ -d "$base/app" ]; then mv "$base/app" "$stage/previous"; fi
mv "$stage/app" "$base/app"
printf '%s\n' 'Installed Copyblock Host. No service state was changed.' \
    'Configure your adapter with the key in /etc/copyblock-host/host.env.' \
    'Run sudo systemctl daemon-reload, then sudo systemctl enable --now copyblock-host on first use.' \
    'After an upgrade, use sudo systemctl restart copyblock-host when ready.'
