# Sift website and update feeds

Vercel application for the Sift homepage, update feeds and download redirects.

Site URL: `https://sift-updates.vercel.app`

## Deploy to Vercel

1. Import the Sift repository in the Vercel dashboard.
2. Set **Root Directory** to `website`. This is required: if Root Directory is empty, Vercel serves the repository root and every update endpoint returns HTTP 404.
3. Use **Framework Preset: Other**. No build command and no dependencies are needed.
4. Deploy. A project named `sift-updates` gets the URL above.

Optional environment variables:

| Name | Purpose |
| --- | --- |
| `GITHUB_TOKEN` | Read-only GitHub token. Raises the GitHub API limit from 60 to 5000 requests per hour. |
| `GITHUB_REPO` | Override `yashiscool123/Sift`. |
| `SITE_URL` | Public site URL used when request headers do not give one. |

## Endpoints

| Endpoint | Used by | Response |
| --- | --- | --- |
| `/api/updates/windows` | Sift for Windows | Channel feed with `stable`, `beta`, `nightly`. |
| `/api/updates/android` | Sift for Android | GitHub release list format with APK download links through this site. |
| `/api/updates/store` | Play Store builds of Sift and Sift TV | Remote update config from `update-config.json`. |
| `/api/updates` | Homepage and discovery | Summary of all update channels. |
| `/api/download/android?tag=...&asset=...` | APK downloads | Redirect to the GitHub release APK. |
| `/api/download/windows?tag=...&asset=...` | Windows installer downloads | Redirect to the GitHub release installer. |
| `/api/health` | Monitoring | Health check. |

## How updates are served

- Windows feed data comes from the root `windows-update.json` and `win-*` GitHub Releases. The API picks the highest version for each channel and rewrites installer links to `/api/download/windows`.
- Android releases come from GitHub Releases for `yashiscool123/Sift`. APK links in the response go through `/api/download/android`.
- Store config comes from the root `update-config.json`.
- Update files stay on GitHub Releases. The download routes on Vercel redirect to those files, so large binaries do not count against Vercel limits.
- Responses are cached in memory and on the Vercel CDN for a short time. New releases appear without a new deployment.

## Local check

```sh
cd website
npm run dev
```

Open `http://127.0.0.1:3000` and try `/api/updates/windows` and `/api/updates/android`.

## Client URLs

If the Vercel project gets a different domain, change these files:

- `src/Sift.Core/Updates/UpdateCheckService.cs` (`DefaultFeedUrl`)
- `app/src/github/java/app/ys/sift/update/GitHubUpdateController.kt`
- `app/src/store/java/app/ys/sift/update/StoreUpdateController.kt`
- `blockadstv/src/store/java/app/ys/sifttv/update/StoreUpdateController.kt`
- `metadata/app.ys.sift.yml`
- `app/src/main/java/app/ys/sift/ui/about/AboutScreen.kt`
