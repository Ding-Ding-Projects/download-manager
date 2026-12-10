# Build and installer delivery

The supported build entrypoint is `build.bat`. It acquires the .NET 10 SDK into a user-scoped location when the SDK is missing, restores declared NuGet packages, and publishes a self-contained Windows application and native messaging host under `packaging/artifacts/publish/`.

On 2026-12-10, `build.bat /s` completed with exit code `0` and published both outputs. This was a source build only; no tests, runtime flows, browser interaction, or installer lifecycle were exercised.

```powershell
.\build.bat --run
```

The installer entrypoint is `build-installer.bat`. It packages the published application and extension payload with Squirrel.Windows. Local runs publish a normal GitHub release only after the source tree is clean and the current `main` source revision is present on `origin/main`. Use `/no-publish` only in an automated release job that will publish the same generated assets itself.

The Squirrel NuGet package uses a three-part numeric version. `DOWNLOAD_MANAGER_PACKAGE_VERSION` may provide that value; otherwise the build derives `1.0.<build-seconds>`. The public release tag remains separate in `DOWNLOAD_MANAGER_VERSION` and may include the workflow run attempt. The installer entrypoint rejects a package version with a different shape before packaging.

```powershell
.\build-installer.bat
```

Squirrel.Windows output is unsigned. Windows may display an unknown-publisher warning. The release workflow builds and publishes a normal release for each successful update of `main` or manual dispatch. It does not run tests or lint.

When the Squirrel.Windows packaging step fails, the workflow attempts to retain its exact `packaging/artifacts/releasify.log` output, the tool-adjacent `packaging/artifacts/nuget-cache/squirrel.windows/2.0.1/tools/SquirrelSetup.log`, and a small metadata file with the run ID, source SHA, job outcome, runner name and platform, and UTC collection time. The [Squirrel.Windows FAQ](https://github.com/Squirrel/Squirrel.Windows/blob/develop/docs/faq.md) identifies `SquirrelSetup.log` as the source of `--releasify` diagnostics. These files are checked defensively and uploaded for seven days when present. Missing files produce a warning; collection and upload errors cannot change the packaging result or publish a release. The metadata contains no source, credentials, dependency contents, caches, or arbitrary logs.

The release workflow sets `SQUIRREL_TEMP` to a writable directory beneath the runner's temporary folder in both the preparation and packaging steps. [Squirrel.Windows issue #1081](https://github.com/Squirrel/Squirrel.Windows/issues/1081) describes this setting resolving a related `-1` releasify failure where the default temporary location was unsuitable to the build account. This is a diagnostic mitigation only; it does not establish the cause of this project's failure.

An earlier workflow revision placed `${{ runner.temp }}` in the job-level `env` block. GitHub does not make the `runner` context available at that key; the [context availability table](https://docs.github.com/en/actions/reference/workflows-and-actions/contexts#context-availability) permits it in step-level `env`. Runs [48486466360](https://github.com/Ding-Ding-Projects/download-manager/actions/runs/48486466360) and [48486535272](https://github.com/Ding-Ding-Projects/download-manager/actions/runs/48486535272), on source `afe2f3c3ffaa6bf6777c0ecf4466142618a99ce6`, both failed before job execution and returned an empty `jobs` array. The workflow is not verified as fixed until a later run reports jobs. The Squirrel.Windows `-1` root cause remains unknown.

Run `48493415709` on source `4280b491a979ca44ab85d78c25cf3abfb2616702` reached the package step and again failed with `Squirrel.Windows exited with code -1`. Diagnostics uploaded and normal release publication was skipped. The current change separates the three-part package version from the public release tag to address a suspected Squirrel parser mismatch. A local `build-installer.bat /s /no-publish` completed with exit code `0` on source `fecbbdae352213b40f38ea4ff37ea4c4efe4614d`, producing `Setup.exe` and `RELEASES`. This result does not verify the remote workflow or publish a release; the cause remains unconfirmed until the remote run completes.

Runs `48495232868` and `48496101925` completed Squirrel packaging successfully but failed in `Publish normal release` because the workflow requested the absent `started_at` field. A readback through `gh api` confirmed the response field is `run_started_at`.

Run `48496642204` succeeded on source `3e2bed96b36dd91e82936b67b66aa8f82be4f9a8`, and run `48498574174` succeeded on source `4fd98982765d68644e081ca4a7e3e3ccfe9124a3`. Both runs read `run_started_at`, completed Squirrel packaging, and published normal releases. The latest release `v1.0.21.1` is neither draft nor prerelease and has `Setup.exe`, `RELEASES`, and `DownloadManager-1.0.21-full.nupkg` assets.

On `712230cda61a30d1f9bc5e84e6cd5254a98113e6`, `build-installer.bat /s /no-publish` compiled the Anotepad note handler and completed local Squirrel packaging with exit code `0`. It created package version `1.0.219053096`, `Setup.exe`, and `RELEASES`. This local command does not publish a normal release; the GitHub Actions workflow publishes on a `main` update. Runtime flows and tests were not run.

On `4357009`, the local build compiled the Paste2Org handler and completed Squirrel packaging with exit code `0`. It created package version `1.0.219053858`, `Setup.exe`, and `RELEASES`. The command used `/no-publish`; no normal release was created from this local build. Runtime behavior and tests remain unverified.

## Current delivery gaps

- The dedicated visual build companion is not included in this delivery slice.
- Installed update behavior, per-user command registration, fresh-machine acquisition, and the complete installer lifecycle still require implementation before those capabilities can be claimed.
- The browser extension and native host are packaged when their source payload is present, but native-host registration and extension installation are separate product tasks.
- Restore reported three NU1902 advisories for SharpCompress 0.17.1 and an NU1701 target mismatch for DeltaCompressionDotNet 1.1.0 in the pinned Squirrel tooling. The installer has been built and published; the advisories and installed lifecycle remain unresolved.
