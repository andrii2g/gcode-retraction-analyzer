# Packaging and distribution

## MVP decision

The MVP is distributed as framework-dependent, single-file CLI archives. It is not a NuGet package because the supported product surface is the executable rather than its internal assemblies.

Framework-dependent publishing keeps artifacts smaller and leaves .NET runtime servicing to the installed runtime. Users need a compatible .NET 10 runtime.

## Windows x64

    dotnet publish src/GCode.RetractionAnalyzer.Cli/GCode.RetractionAnalyzer.Cli.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o artifacts/publish/win-x64

Smoke test:

    artifacts/publish/win-x64/gcode-retraction-analyzer.exe --help
    artifacts/publish/win-x64/gcode-retraction-analyzer.exe analyze samples/minimal-relative.gcode --no-html --quiet

## Linux x64

    dotnet publish src/GCode.RetractionAnalyzer.Cli/GCode.RetractionAnalyzer.Cli.csproj -c Release -r linux-x64 --self-contained false -p:PublishSingleFile=true -o artifacts/publish/linux-x64

Smoke test on Linux with .NET 10:

    chmod +x artifacts/publish/linux-x64/gcode-retraction-analyzer
    artifacts/publish/linux-x64/gcode-retraction-analyzer --help
    artifacts/publish/linux-x64/gcode-retraction-analyzer analyze samples/minimal-relative.gcode --no-html --quiet

Cross-publishing on Windows validates the publish graph, but not Linux execution.

## Self-contained alternative

Release owners may use self-contained true when runtime-independent archives are required. This increases artifact size and requires runtime packs for every target RID.

## Native AOT assessment

Native AOT is not enabled for the MVP. Production JSON uses source generation and embedded HTML assets are compatible in principle, but AOT adds native toolchain requirements and a platform test matrix without evidence that startup is a bottleneck. Reassess after measuring startup and distribution needs.

## Release checklist

1. Run restore, build, tests, and formatting verification.
2. Run the 10/100 MiB benchmark.
3. Publish Windows and Linux artifacts.
4. Execute smoke tests on each target OS.
5. Verify HTML has no network dependency.
6. Record checksums and release notes.
7. Create the Git tag and GitHub release after the release owner approves the verified artifacts.
