## Summary

<!-- Briefly describe what this change does and why. -->

## Changes

-

## Validation

- [ ] `dotnet build Shmuelie.Dsc.slnx -c Release`
- [ ] `dotnet test --solution Shmuelie.Dsc.slnx -c Release --no-build`
- [ ] `dotnet format Shmuelie.Dsc.slnx --verify-no-changes --no-restore`
- [ ] `./eng/package/Test-Packages.ps1 -Configuration Release` (when packaging or public APIs change)
