# Serving assets from Cloudflare R2

The API's `/assets/...` routes (images, audio, voiceover, video) redirect to R2 when
`Assets:CdnBaseUrl` is set. Bucket keys mirror the API path, so
`https://apis.fredrick.in/assets/audio/Psalms/1.mp3` → `302` → `https://cdn.fredrick.in/assets/audio/Psalms/1.mp3`.

Leave `CdnBaseUrl` empty to keep serving from `/opt/apps/vivapis-assets` (the local-dev default, and the rollback path).

## 1. Create the bucket and public domain (Cloudflare dashboard)

1. **R2 → Create bucket**, e.g. `vivapis-assets`.
2. **Bucket → Settings → Custom Domains → Connect domain** → `cdn.fredrick.in`
   (the domain must be on Cloudflare DNS). Don't use the `r2.dev` URL in production: it's rate-limited and not cached.
3. **Bucket → Settings → CORS policy** (needed because the app fetches JSON across origins after the redirect):
   ```json
   [{
     "AllowedOrigins": ["*"],
     "AllowedMethods": ["GET", "HEAD"],
     "AllowedHeaders": ["Range"],
     "ExposeHeaders": ["Content-Length", "Content-Range", "Accept-Ranges", "ETag"],
     "MaxAgeSeconds": 86400
   }]
   ```
   Use `*`, not a list of app origins: after the API's cross-origin redirect the browser sends `Origin: null`, so a list like `https://localhost` never matches. The assets are public anyway.
   Check it with: `curl -sI -H "Origin: null" https://cdn.fredrick.in/assets/voiceover/audio_bibles.json`. The response must include `Access-Control-Allow-Origin`.
4. **R2 → Manage API tokens → Create token** with *Object Read & Write* on this bucket only. Note the Access Key ID, Secret, and the account endpoint.
5. Optional: under **Caching → Cache Rules** for `cdn.fredrick.in`, set a long Edge TTL (assets rarely change).

## 2. Upload the files (on the VPS)

```bash
sudo apt install -y rclone
rclone config create r2 s3 provider=Cloudflare \
  access_key_id=<KEY_ID> secret_access_key=<SECRET> \
  endpoint=https://<ACCOUNT_ID>.r2.cloudflarestorage.com acl=private

# Keys must start with assets/ to match the API paths
rclone copy /opt/apps/vivapis-assets r2:vivapis-assets/assets --progress --checksum
rclone check /opt/apps/vivapis-assets r2:vivapis-assets/assets --one-way
```

Re-run `rclone copy` whenever you add assets.

## 3. Switch the API over

```bash
cd <folder containing docker-compose.yml>
echo 'ASSETS_CDN_BASE_URL=https://cdn.fredrick.in' >> .env
docker compose up -d --build api
```

## 4. Verify

```bash
curl -sI https://apis.fredrick.in/assets/voiceover/audo_bibles.json | grep -iE '^(HTTP|location)'
#   HTTP/2 302 · location: https://cdn.fredrick.in/assets/voiceover/audo_bibles.json
curl -sI -H 'Range: bytes=0-99' https://cdn.fredrick.in/assets/audio/<some-file>.mp3 | head -1
#   HTTP/2 206
curl -s -o /dev/null -w '%{http_code}\n' 'https://apis.fredrick.in/assets/audio/..%2Fappsettings.json'
#   400
```

Then test audio playback and images in the Android app.

**Rollback:** remove `ASSETS_CDN_BASE_URL` from `.env` and `docker compose up -d api`. Keep the local volume until R2 has been stable for a while.

## Later (app side)

Once stable, point the Ionic app's asset URLs straight at `https://cdn.fredrick.in/assets/...` to skip the redirect hop.
Keep the API redirects so older installed app versions keep working.
