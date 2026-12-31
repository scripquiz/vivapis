# New VPS Deployment — Viviliam API (test on fredrick.in)

The new VPS is tested first on the test domain:

| What | Test domain | Production (later) |
|---|---|---|
| API | `apis.fredrick.in` | `apis.viviliam.com` |
| Assets (R2 CDN) | `cdn.fredrick.in` | `cdn.fredrick.in` or `cdn.viviliam.com` |

Nothing in the repo changes for the test. `docker-compose.yml` stays the same. The domain in `nginx.conf` is switched on the VPS only (step 5), so the repo keeps `apis.viviliam.com` for production.
Where `LINUX_VPS_SETUP.md` differs, follow this file. For R2 setup, see `R2_ASSETS.md`.

---

## 0. Before you start (on the PC)

- [ ] Commit and push the `KVM2-R2` branch, so the VPS gets the latest code.
- [ ] `fredrick.in` shows **Active** in the Cloudflare dashboard.
- [ ] R2 bucket → Settings → Custom Domains: `cdn.fredrick.in` shows **Active**.
- [ ] Have the `Notifications` XML files ready to copy.

## 1. Create the VPS (Hostinger panel)

- OS: **Ubuntu 24.04**, the plain OS template (no control panel).
- Add your SSH public key if offered.
- Note the VPS IP.

## 2. DNS for the test API (Cloudflare → fredrick.in → DNS → Records)

Add a record:

| Type | Name | Content | Proxy status |
|---|---|---|---|
| A | `apis` | `<VPS_IP>` | **DNS only (grey cloud)** |

Grey cloud means traffic goes straight to the VPS, so certbot and nginx behave the same as in production.
Check it from the PC (it should show the VPS IP):

```powershell
nslookup apis.fredrick.in
```

## 3. First login and basic security

```bash
ssh root@<VPS_IP>
apt update && apt upgrade -y
ufw allow OpenSSH && ufw allow 80 && ufw allow 443 && ufw enable
apt install -y fail2ban
```

> Run `ufw allow OpenSSH` before `ufw enable`, or the firewall locks you out.

## 4. Install Docker

```bash
curl -fsSL https://get.docker.com | sh
docker --version && docker compose version
```

## 5. Get the code and switch nginx to the test domain

```bash
cd /opt
git clone -b KVM2-R2 https://github.com/<your-account>/vivapis.git
cd vivapis
sed -i 's/apis\.viviliam\.com/apis.fredrick.in/g' nginx.conf
grep -n fredrick nginx.conf      # expect 4 lines: 2x server_name, 2x ssl_certificate
```

If the repo is private, set up a GitHub deploy key or token before cloning.

## 6. Folders and settings

```bash
mkdir -p /opt/apps/Notifications /opt/apps/vivapis-assets
echo 'ASSETS_CDN_BASE_URL=https://cdn.fredrick.in' > /opt/vivapis/.env
cat /opt/vivapis/.env
```

Copy the Notifications files from the PC (PowerShell):

```powershell
scp -r "D:\path\to\Notifications\*" root@<VPS_IP>:/opt/apps/Notifications/
```

`/opt/apps/vivapis-assets` stays empty, since assets come from R2.

## 7. SSL certificate for the test domain (before starting nginx, so port 80 is free)

```bash
apt install -y certbot
certbot certonly --standalone -d apis.fredrick.in --agree-tos -m <your-email> --non-interactive
ls /etc/letsencrypt/live/apis.fredrick.in/     # expect fullchain.pem and privkey.pem
```

Automatic renewal also needs port 80, so stop nginx briefly while it runs:

```bash
cat >> /etc/letsencrypt/renewal/apis.fredrick.in.conf <<'EOF'
pre_hook = docker stop vivapis-nginx
post_hook = docker start vivapis-nginx
EOF
certbot renew --dry-run
```

## 8. Start

```bash
cd /opt/vivapis
docker compose up -d --build
docker compose ps               # api and nginx should be "Up"
docker compose logs -f api      # Ctrl+C to exit
```

## 9. Test (PowerShell on the PC)

```powershell
# HTTPS works and the API answers
curl.exe -sI https://apis.fredrick.in/

# Expect 302 with location: https://cdn.fredrick.in/assets/voiceover/audo_bibles.json
curl.exe -sI https://apis.fredrick.in/assets/voiceover/audo_bibles.json

# Follow the redirect: expect 200 from the CDN
curl.exe -sIL https://apis.fredrick.in/assets/voiceover/audo_bibles.json

# Path traversal is blocked: expect 400
curl.exe -s -o NUL -w "%{http_code}" "https://apis.fredrick.in/assets/audio/..%2Fappsettings.json"
```

## 10. Test with the Android app

- In a **debug/test build only**, change the app's API base URL to `https://apis.fredrick.in`.
- Check audio playback and seeking, images, the JSON lists and notifications.
- Don't release this build. The store app stays on `apis.viviliam.com`.

## 11. Updating the test server

nginx.conf has a local edit, so reset it before pulling, then apply it again:

```bash
cd /opt/vivapis
git checkout nginx.conf
git pull
sed -i 's/apis\.viviliam\.com/apis.fredrick.in/g' nginx.conf
docker compose up -d --build
```

---

## 12. Go live on apis.viviliam.com (when testing passes)

1. **GoDaddy DNS:** point the A record `apis` to the new VPS IP. Wait until `nslookup apis.viviliam.com` shows it.
2. **On the VPS:**

   ```bash
   cd /opt/vivapis
   git checkout nginx.conf          # back to apis.viviliam.com
   docker compose stop nginx        # free port 80 for certbot
   certbot certonly --standalone -d apis.viviliam.com --agree-tos -m <your-email> --non-interactive
   cat >> /etc/letsencrypt/renewal/apis.viviliam.com.conf <<'EOF'
   pre_hook = docker stop vivapis-nginx
   post_hook = docker start vivapis-nginx
   EOF
   docker compose up -d
   ```

3. **Re-run step 9** with `apis.viviliam.com`.
4. Keep the old VPS for a few days, then cancel it.
5. Optional: delete the `apis` record for `fredrick.in` in Cloudflare, and remove the test certificate with `certbot delete --cert-name apis.fredrick.in`.
6. From now on, update with:

   ```bash
   cd /opt/vivapis && git pull && docker compose up -d --build
   ```
