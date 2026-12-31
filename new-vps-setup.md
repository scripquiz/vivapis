# VPS Setup — Viviliam API (test server)

| What | Address |
|---|---|
| API | `https://apis.fredrick.in` |
| Assets (Cloudflare R2) | `https://cdn.fredrick.in` |

Follow the steps in order. Run commands **on the VPS** unless the step says **PC**.
For the R2 bucket itself, see `R2_ASSETS.md`.

---

## Step 1 — Check before you start (PC)

- [ ] Latest code is pushed to the `KVM2-R2` branch.
- [ ] Cloudflare shows `fredrick.in` as **Active**.
- [ ] R2 bucket → Settings → Custom Domains shows `cdn.fredrick.in` as **Active**.
- [ ] The `Notifications` XML files are on the PC.

## Step 2 — Create the VPS (Hostinger panel)

1. OS: **Ubuntu 24.04** (plain, no control panel).
2. Add your SSH key if asked.
3. Write down the VPS IP.

## Step 3 — Point the domain at the VPS (Cloudflare)

Cloudflare → `fredrick.in` → DNS → Records → **Add record**:

| Type | Name | Content | Proxy |
|---|---|---|---|
| A | `apis` | `<VPS_IP>` | **DNS only** (grey cloud) |

Check from the **PC** (should print the VPS IP):

```powershell
nslookup apis.fredrick.in
```

## Step 4 — Log in and secure the server

```bash
ssh root@<VPS_IP>
apt update && apt upgrade -y
ufw allow OpenSSH && ufw allow 80 && ufw allow 443 && ufw enable
apt install -y fail2ban certbot
```

> Keep `ufw allow OpenSSH` before `ufw enable`, or you lock yourself out.

## Step 5 — Install Docker

```bash
curl -fsSL https://get.docker.com | sh
docker compose version
```

## Step 6 — Get the code

```bash
cd /opt
git clone -b KVM2-R2 https://github.com/<your-account>/vivapis.git
cd /opt/vivapis
```

Set the nginx domain:

```bash
sed -i -E 's/(server_name ).*;/\1apis.fredrick.in;/; s#/live/[^/]+/#/live/apis.fredrick.in/#' nginx.conf
grep -nE 'server_name|ssl_certificate' nginx.conf
```

All 4 lines must show `apis.fredrick.in`.

## Step 7 — Create folders and the `.env` file

```bash
mkdir -p /opt/apps/Notifications /opt/apps/vivapis-assets
echo 'ASSETS_CDN_BASE_URL=https://cdn.fredrick.in' > /opt/vivapis/.env
```

Copy the Notifications files from the **PC**:

```powershell
scp -r "D:\path\to\Notifications\*" root@<VPS_IP>:/opt/apps/Notifications/
```

(`/opt/apps/vivapis-assets` stays empty — assets come from R2.)

## Step 8 — Get the SSL certificate

Do this **before** starting the containers (certbot needs port 80 free).

```bash
certbot certonly --standalone -d apis.fredrick.in --agree-tos -m <your-email> --non-interactive
ls /etc/letsencrypt/live/apis.fredrick.in/
```

You should see `fullchain.pem` and `privkey.pem`.

## Step 9 — Start the API

```bash
cd /opt/vivapis
docker compose up -d --build
docker compose ps
```

Both `vivapis-api` and `vivapis-nginx` should be **Up**. To see logs: `docker compose logs -f api` (Ctrl+C to exit).

## Step 10 — Set up automatic certificate renewal

Renewal needs port 80, so nginx is stopped for a moment while it runs:

```bash
cat >> /etc/letsencrypt/renewal/apis.fredrick.in.conf <<'EOF'
pre_hook = docker stop vivapis-nginx
post_hook = docker start vivapis-nginx
EOF
certbot renew --dry-run
```

It should end with **"Congratulations, all simulated renewals succeeded"**.

## Step 11 — Test (PC)

```powershell
# 1. API answers over HTTPS
curl.exe -sI https://apis.fredrick.in/api/notifications

# 2. Asset redirects to the CDN (expect 302, location: https://cdn.fredrick.in/assets/...)
curl.exe -sI https://apis.fredrick.in/assets/voiceover/audo_bibles.json

# 3. Following the redirect works (expect 200 at the end)
curl.exe -sIL https://apis.fredrick.in/assets/voiceover/audo_bibles.json

# 4. Path traversal is blocked (expect 400)
curl.exe -s -o NUL -w "%{http_code}" "https://apis.fredrick.in/assets/audio/..%2Fappsettings.json"
```

Then, in a **debug build only** of the Android app, set the API URL to `https://apis.fredrick.in` and check audio, images and notifications.

---

## Updating the server later

```bash
cd /opt/vivapis
git checkout nginx.conf
git pull
sed -i -E 's/(server_name ).*;/\1apis.fredrick.in;/; s#/live/[^/]+/#/live/apis.fredrick.in/#' nginx.conf
docker compose up -d --build
```

| What changed | What to run |
|---|---|
| Code, `Dockerfile` or `.csproj` | `docker compose up -d --build` |
| Only `.env` | `docker compose up -d` |
| Only `Notifications/*.xml` | nothing — files are read on each request |
