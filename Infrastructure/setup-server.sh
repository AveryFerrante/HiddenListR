#!/usr/bin/env bash
set -euo pipefail

APP_PORT="${APP_PORT:-5000}"
SSH_PORT="${SSH_PORT:-22}"
SERVER_NAME="${SERVER_NAME:-_}"
NGINX_SITE_NAME="${NGINX_SITE_NAME:-hiddenlistr}"

export DEBIAN_FRONTEND=noninteractive

if [ "$(id -u)" -eq 0 ]; then
    SUDO=()
else
    SUDO=(sudo)
fi

if [ ! -f /etc/os-release ]; then
    echo "Unsupported system: /etc/os-release not found." >&2
    exit 1
fi

. /etc/os-release

if [ "${ID:-}" != "ubuntu" ] || [ -z "${VERSION_ID:-}" ]; then
    echo "This script supports Ubuntu only." >&2
    exit 1
fi

echo "Updating package lists..."
"${SUDO[@]}" apt update
"${SUDO[@]}" apt install -y ca-certificates curl wget gnupg

if ! command -v dotnet >/dev/null 2>&1 || ! dotnet --list-sdks | grep -qE '^10\.' || ! dotnet --list-runtimes | grep -q '^Microsoft.AspNetCore.App 10\.'; then
    echo "Installing .NET 10 SDK and ASP.NET Core runtime..."
    MICROSOFT_REPO_PACKAGE="$(mktemp)"
    curl -fsSL "https://packages.microsoft.com/config/ubuntu/${VERSION_ID}/packages-microsoft-prod.deb" -o "$MICROSOFT_REPO_PACKAGE"
    "${SUDO[@]}" dpkg -i "$MICROSOFT_REPO_PACKAGE"
    rm -f "$MICROSOFT_REPO_PACKAGE"
    "${SUDO[@]}" apt update
    "${SUDO[@]}" apt install -y dotnet-sdk-10.0 aspnetcore-runtime-10.0
fi

echo "Installing sqlite3, nginx, and ufw..."
"${SUDO[@]}" apt install -y sqlite3 nginx ufw

echo "Installing dotnet-ef 10..."
if dotnet tool list --global | grep -q 'dotnet-ef'; then
    dotnet tool update --global dotnet-ef --version '10.*'
else
    dotnet tool install --global dotnet-ef --version '10.*'
fi

printf '%s\n' 'export PATH="$PATH:$HOME/.dotnet/tools"' | "${SUDO[@]}" tee /etc/profile.d/dotnet-tools.sh >/dev/null
"${SUDO[@]}" chmod 0644 /etc/profile.d/dotnet-tools.sh
export PATH="$PATH:$HOME/.dotnet/tools"

echo "Configuring nginx reverse proxy..."
NGINX_CONFIG_FILE="/etc/nginx/sites-available/${NGINX_SITE_NAME}"
TMP_CONFIG="$(mktemp)"
cat > "$TMP_CONFIG" <<EOF
server {
    listen 80;
    server_name ${SERVER_NAME};

    location / {
        proxy_pass http://127.0.0.1:${APP_PORT};
        proxy_http_version 1.1;
        proxy_set_header Host \$host;
        proxy_set_header X-Real-IP \$remote_addr;
        proxy_set_header X-Forwarded-For \$proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Host \$host;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_set_header Upgrade \$http_upgrade;
        proxy_set_header Connection "upgrade";
    }
}
EOF
"${SUDO[@]}" install -m 0644 "$TMP_CONFIG" "$NGINX_CONFIG_FILE"
rm -f "$TMP_CONFIG"
"${SUDO[@]}" ln -sfn "$NGINX_CONFIG_FILE" "/etc/nginx/sites-enabled/${NGINX_SITE_NAME}"
"${SUDO[@]}" rm -f /etc/nginx/sites-enabled/default
"${SUDO[@]}" nginx -t
"${SUDO[@]}" systemctl enable --now nginx
"${SUDO[@]}" systemctl restart nginx

echo "Configuring UFW..."
"${SUDO[@]}" ufw default deny incoming
"${SUDO[@]}" ufw default allow outgoing
"${SUDO[@]}" ufw allow "${SSH_PORT}/tcp"
"${SUDO[@]}" ufw allow 80/tcp
"${SUDO[@]}" ufw allow 443/tcp
"${SUDO[@]}" ufw --force enable

echo "Installed versions:"
dotnet --version
dotnet ef --version
sqlite3 --version
nginx -v 2>&1
"${SUDO[@]}" ufw status verbose

echo "Server setup complete."
