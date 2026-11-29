## What and why

<!-- The problem in a sentence or two, and what this change does about it. Link the issue it closes. -->

Closes #

## Changes

<!-- Only what a reviewer needs. Delete the bullets that do not apply. -->

-

## How it was tested

<!-- "Works" is not a test result. Say what you ran and what you saw. -->

- [ ] `dotnet build Netrix\Netrix.csproj -c Debug -p:Platform=x64`
- [ ] `dotnet test Tests\Tests.csproj -p:Platform=x64`
- [ ] Manual run — mode: <!-- Process / TUN / Share / Web -->, Windows: <!-- 10 or 11, build number -->

## Checklist

- [ ] The change is focused; no unrelated reformatting, no generated files, no version bump
- [ ] Tests added or updated where behaviour changed (see `Tests/`)
- [ ] `CHANGELOG.md` updated under `Unreleased` if a user would notice the change
- [ ] User-visible strings go through `i18N.Translate`, with the keys added
- [ ] `.docs/` updated if the change alters an assumption recorded there
- [ ] Helpers in `Other/` rebuilt if touched, and the pull request says how they were exercised
- [ ] Not a security report — those go through [SECURITY.md](SECURITY.md)

## Screenshots

<!-- For anything visible in the window: before and after. Delete for backend-only changes. -->
