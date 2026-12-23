# Platform boundary

The KillerBench.Engine is being split into a platform-neutral core and per-platform provider projects. This document records the boundary and the migration rules. Behavior does not change during the move.

## Projects

- `Engine.Core/KillerBench.Engine.Core.csproj` (`net10.0`, no dependencies, warnings as errors): the platform-neutral recipe model, primitive library contract, expectation evaluator, recipe runner and journal contract. Nothing in Core references the Engine. New cross-platform work (packs, symptom triage, the goal runner) is written here first.
- `Engine/KillerBench.Engine.csproj` (`net10.0`): the existing Windows diagnostics library. It holds evidence records, findings, catalogs, planning, option validation, journals, recovery contracts, reports, parsers for saved evidence, and the host interfaces that providers implement. Its target state is a Windows implementation of Core's primitives plus the analysis code that only makes sense for Windows evidence. Its non-host code must not reference `Microsoft.Win32`, `System.ServiceProcess`, `System.Management`, `WindowsIdentity`, `SafeHandles` or P/Invoke. Launching a bounded process through `BoundedTool` is platform-neutral and stays in core; the Windows commands that core collectors currently pass to it are data, and phase B moves them into recipe packs.
- `Engine.Windows/KillerBench.Engine.Windows.csproj` (`net10.0`, Windows providers): every `Windows*Host`, native collector, native executor and Windows command construction. It references core and receives `InternalsVisibleTo` so shared bounded-tool helpers stay internal during the move.
- `Engine.Linux/KillerBench.Engine.Linux.csproj` (`net10.0`, no packages, builds to native code): everything for Linux. It references only Core, never `Engine` or `Engine.Windows`. `Cli.Linux` is its command line, and `Helper.Linux` is the one program that runs as root.
- A future `Engine.MacOS` project follows the shape of `Engine.Linux`.

`Engine.Windows` stays on `net10.0` rather than `net10.0-windows` so `killerbench-cli` keeps its current target framework.

## Linux

- **One way to the computer.** Checks ask `ILinuxSystem` and nothing else: run a tool, read a file, list a folder, ask the kernel about a file or a disk. `LinuxSystem` is the real one. The tests use a computer made of recorded answers, so they run on any system.
- **An unanswered question is an exception.** A missing tool, a refused file, a timeout and an unknown form all throw, and `LinuxProbe` is the one place that turns that into Incomplete. A check can't forget it.
- **One check, three uses.** A `LinuxCheck` is a line in the scan, a probe for the recipe engine and a step in the list of problems. Results use the shared `CheckResult` from Core.
- **Reading leaves nothing behind.** A tool that writes a log or a cache even when it only reads gets a folder of its own, which is deleted afterward (`LeavesNothing`).
- **Repairs stay apart from checks.** `LinuxRepairs` lists them with the systems they were tried on. Everywhere else, newer versions of the same system included, the recipe has no action and the check shows the command. Only a call that says `Changes` may change the computer, and it is never ended.
- **A repair has its own look.** It lists what there is to pick and must come out the same for the person and for root, so it asks only for what both can see. The scan offers a repair exactly when its look finds something (`LinuxRepairs.FittingAsync`), and no check knows about repairs.
- **What belongs to the person stays with the person.** `Personal` repairs need no password, are refused as root, and keep their records in `~/.local/share/KillerBench/Repairs`. `RepairHands` sends every request to the right side.
- **Root is a separate program.** `HelperRequest` has no field for a command or a path, only names from KillerBench's own lists, and everything unexpected is refused. The helper looks again by itself and acts only on the finding that the person confirmed (`RepairPreview.Fingerprint`). It works only as root from `HelperPlace.Program`.
- **A repair is a job of the system.** The first helper that polkit starts only reads the request and hands it to `systemd-run`, so a closed window can't cut a repair off. "Nothing was changed" is said only when no helper had said `Started`. After that, only the record in `/var/lib/killerbench` knows.
- **One repair for every package manager.** A repair has one name on every system, and its three parts ask `PackageManager.Of`. `Apt` and `Rpm` turn what apt, dnf and zypper would do into the same `PackagePlan`. A plan whose lines and summary don't add up is refused.
- **What is confirmed is what is done.** dnf and zypper work from the lists that are there, in the look and in the change (`cacheonly=metadata`, `--no-refresh`), because fresh lists would make another plan.
- **Root can look, too.** Where only root sees what a repair is about (`RootLooks`, named for each system), the window asks the helper for the preview, with the permission that only looks. A scan then believes the check and doesn't look twice.
- **A person confirms the whole list.** A repair that changes more than what was picked has a closer look (`LookAt`, or `Look` when there is nothing to pick) that names every package with its version. That list is part of the confirmation, so a list that has changed since is refused. A practice run of the package manager is judged by its lines and never by its exit code.
- **"Nothing was changed" has to be certain.** A tool that failed leaves its record open, except when its own words say that it stopped before it did anything (`Untouched`), such as a lock or a download that failed.
- **The computer has to start afterward.** Startup repairs prove the whole result: the kernels that stay, the drivers inside the startup file, and the boot menu with every kernel and every other system. What `NeedsPower` doesn't start on a nearly empty battery, and `SleepLock` holds off sleep and shutdown while a job runs.
- **No umask in the helper.** Its tools would take it over and write system files that nobody else can read. The record folder itself is closed instead.

## Identity scheme

`WorkflowKind` and `RepairKind` remain in core for now. They are catalog identifiers, not platform APIs, and 184 files carry about 2,400 references to them. Replacing them with string identifiers is deferred to phase B, where declarative recipe packs introduce string recipe IDs and the enums become a Windows-pack alias table. Phase A only moves compilation units.

## Provider registry

Core never constructs a platform host. `PlatformProviders` in core holds factories that a provider assembly registers at startup: `WindowsEngine.Register()` is called first thing in the desktop app, the CLI and the Checks runner. Core code that previously wrote `new WindowsWorkflowHost()` now calls `PlatformProviders.CreateWorkflowHost(progress)`; the same applies to `CreateServicingRepairCommandHost()`. An unregistered call throws `PlatformNotSupportedException` with the registration instruction. Callers that pass an explicit host are unaffected.

## Migration rules

1. Move one host or collector at a time with `git mv`, then build the solution and run the full Checks suite before the next move.
2. A moved file keeps its namespace `KillerBench.Engine` so callers do not change.
3. A core file that needs a provider gets an interface in core and a `Windows*` implementation in the provider project. Existing `I*Host` interfaces are the pattern.
4. Direct `System.Diagnostics.Process` use outside `NativeTool` is consolidated onto `BoundedTool` so one bounded launcher remains.
5. Parsers and models that mention Windows vocabulary but touch no Windows API stay in core so saved evidence can be analyzed on any platform.
6. Phase A is complete when core builds with no Windows API reference and every check passes unchanged.

## Inventory (2026-09-18)

519 Engine source files. 73 files use a true Windows API (52 `Microsoft.Win32` registry readers, 13 P/Invoke, 9 `WindowsIdentity`, plus `ServiceController` and `SafeHandles` users) and must move to the provider project or gain a provider interface. A further 150 or so files carry only an `OperatingSystem.IsWindows()` guard around a bounded Windows command; those stay in core for phase A. Movement so far: WindowsWorkflowHost, WindowsRepairHost, WorkflowOptionProjection and the task, BITS, update, MACE and servicing hosts.
