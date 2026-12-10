# Build and installer delivery

The supported build entrypoint is `build.bat`. It acquires the .NET 10 SDK into a user-scoped location when the SDK is missing, restores declared NuGet packages, and publishes a self-contained Windows application and native messaging host under `packaging/artifacts/publish/`.

On 2026-12-10, `build.bat /s` completed with exit code `0` and published both outputs. This was a source build only; no tests, runtime flows, browser interaction, or installer lifecycle were exercised.

```powershell
.\build.bat --run
```

The installer entrypoint is `build-installer.bat`. It packages the published application and extension payload with Squirrel.Windows. Local runs publish a normal GitHub release only after the source tree is clean and the current `main` source revision is present on `origin/main`. Use `/no-publish` only in an automated release job that will publish the same generated assets itself.

```powershell
.\build-installer.bat
```

Squirrel.Windows output is unsigned. Windows may display an unknown-publisher warning. The release workflow builds and publishes a normal release for each successful update of `main` or manual dispatch. It does not run tests or lint.

## Current delivery gaps

- The dedicated visual build companion is not included in this delivery slice.
- Installed update behavior, per-user command registration, fresh-machine acquisition, and the complete installer lifecycle still require implementation before those capabilities can be claimed.
- The browser extension and native host are packaged when their source payload is present, but native-host registration and extension installation are separate product tasks.
- Restore reported three NU1902 advisories for SharpCompress 0.17.1 and an NU1701 target mismatch for DeltaCompressionDotNet 1.1.0 in the pinned Squirrel tooling. The installer has not been built, and the advisories remain unresolved.
