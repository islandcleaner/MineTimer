# MineTimer 4.0

A portable scheduler for a Windows 10 or 11 x64 PC with .NET Framework 4.8. Open **MinerTimer v4.0.exe** in this folder. To use it on another PC, copy only the executable. Mining still requires SRBMiner-MULTI on the destination PC. The app starts idle by default. There is no service. Sign-in startup is optional. MineTimer changes GPU limits only when you explicitly apply a limit.

The highlighted wattage beside the GPU is its current enforced power limit. MineTimer looks up memory type by exact GPU model and omits the type for unknown or ambiguous variants. Memory capacity and usage come from NVIDIA’s driver.

Windows adapter detection uses DXGI for dedicated video memory, with a Windows video controller fallback. Unknown types display as VRAM. Shared system RAM is excluded. Use the GPU badge to cycle through available adapters. A virtual machine can report only the devices and limits exposed to the guest. The wattage badge uses the enforced NVIDIA limit, then its configured limit if available. A dash means unavailable. Power adjustments remain NVIDIA-only.

## Christmas mode

Toggle **Settings → Christmas mode** to preview the heater dashboard and holiday Settings colors immediately, even when idle. **Save** remembers your choice. **Cancel** restores the previous appearance. The switch never starts mining. The dial shows GPU temperature, not room temperature.

Below the dial, **Output power** shows GPU power draw in watts. **Heat transfer rate** is a Christmas label for the mining hashrate in TH/s. It does not measure heat flow. **Start heating** uses the saved launcher and normal manual mining behavior. **Stop heating** stops the owned miner and disarms its schedule. Power limits remain available in **Settings → GPU power limit**.

## Mining history

Click the chart beside Hashrate. Select 10 minutes, Hourly or Daily for time-weighted averages grouped by local clock intervals. Click Refresh for the latest partial interval. Switch GPU cycles recorded devices for SRBMiner. Only active mining with speed readings is counted. Power is measured GPU draw, including other GPU applications. It excludes CPU and wall losses. A dash means no power reading. A combined miner rate on multiple matched cards is stored with their combined power.

Readings continue about every 15 seconds in the tray and about every six seconds when visible. Local summaries are written about once per minute and on stop. The history view covers the last 90 calendar days. Older files are pruned when a new day is recorded. History begins with this version.

## Power test

Start mining on a single NVIDIA GPU, wait for speed and power readings, then open **Settings → Power test**. The driver must provide a writable power limit and report its current setting. On systems with several GPUs, MineTimer needs a process match. The first and last limits, watt step and minutes per step must be multiples of five. The watt step must divide the range evenly. For example, 140 through 180 W by 5 W gives nine steps. Five minutes each takes about 45 minutes plus sampling and driver delays.

**Start test** requests confirmation and administrator approval for a helper that changes the selected GPU limit. This affects all apps. The test continues when you close the panel. Each step skips the first 30 seconds and waits for fresh hashrate data. Completed points plot average TH/s against measured GPU watts. The table also shows the requested cap and efficiency. The latest recorded set for each GPU is saved locally.

Use **Cancel test** to keep mining, or **Stop all** to end mining too. Schedule boundaries still apply. The helper attempts to restore the starting limit on completion, cancellation, interruption or loss of contact. Verify the limit manually after a driver reset, forced termination or restoration warning. The most efficient setting is highlighted and never automatically applied after the test.

## Appearance and shortcuts

Open **Settings → Background → Choose photo** to select a local JPG, PNG or BMP. The photo is center-cropped to the dashboard. Set card transparency from 0% (solid) to 100% (clear), then click **Apply**. Background changes save independently of other settings. Choose **Restore default → Apply** to remove the saved copy. The original stays untouched. MineTimer stores a scaled copy in `%LOCALAPPDATA%\MineTimer\background.dat` and adds a light or dark tint for readability.

MineTimer follows the Windows app color mode. Changing it under **Settings → Personalization → Colors** updates open MineTimer windows without interrupting a run. The dashboard, dialogs and tray menu use the same palette. The new clock and mountain icon is built into the executable.

Press **Ctrl+,** to open Settings and **Ctrl+O** to browse for a launcher while idle. Close the window to keep MineTimer in the system tray. Right-click the tray icon to quit.

## First run

1. Close other copies of SRBMiner and disable any old schedule that starts it. Use one scheduler at a time.
2. Click **Browse** and choose a trusted `SRBMiner-MULTI.exe` or a `.bat` or `.cmd` file up to 64 KiB that directly invokes `SRBMiner-MULTI.exe`. The launcher runs in its own folder. Only use scripts you trust. Launcher detection does not check every command in a script.
3. For a direct .exe, use **Options** to enter any required arguments, excluding the executable name. Leave it blank only if the miner already knows how to connect. For direct arguments, supply your own pool and public wallet address. Never enter a wallet recovery phrase or private key. EXE arguments are encrypted for the current Windows user when saved, but may be visible in the running process command line.
4. Choose **Whole day** to run continuously, or **Scheduled** to pick the start and end in 24-hour local time. The default 23:00–07:00 covers eight hours across midnight. Use the arrow keys or type the hour and minute separately.
5. Choose a start button. Settings save when you start. Check your first run on the mining PC to confirm the speed, GPU readings and end time.

## Address badge

**Address Found** means the current launcher contains a single receive address with a valid format and checksum for PEARL. Reopen setup to review the address, pool and worker saved by the wizard. Options edits apply to the current launcher and are saved when you start. Confirm the destination against your wallet.

**Address Not Found** also appears for unsupported formats, invalid checksums or a different coin. MineTimer recognizes a literal SRBMiner `--wallet` in EXE arguments or a simple SRBMiner command in a batch file up to 64 KiB. It cannot resolve variables or external configuration files. The badge is informational and does not change scheduling.

## Initialize GPU mining

Open **PRL · Options → Set up PEARL with SRBMiner**. The wizard looks for the neighboring SRBMiner 4.0.0 Windows folder. Browse manually if needed. Enter the public mainnet address, pool and worker. Never enter a recovery phrase or private key.

Give each PC a unique worker name such as GTX1060 or RTX3080. If upgrading from before 3.1.1, save setup again on each PC to use Kryptex’s address.worker format. Enter only the address in the receive address field. MineTimer adds the worker name when it builds the command.

Choose **Initialize mining** to review your payout details. Check the entire address against your wallet. **Save setup** saves the SRBMiner launcher without starting it or changing batch files. Cancel or Escape leaves the setup unchanged.

Version 3.1 keeps SRBMiner settings, PRL history, power-test results and the daily schedule. If a retired profile was active, MineTimer restores the saved SRBMiner profile when available and disables automatic mining until you enable it again. Saving writes only the single supported launcher. Use the current version for future edits.

## Settings

Click **Settings** at the top left or right-click MineTimer in the system tray and choose **Settings…**. Both startup options default to off. Save applies startup settings to the next launch. Cancel discards unsaved startup settings. GPU power limits have a separate Apply button.

**Start with Windows** opens the dashboard when you sign in to your Windows account. Turning it on adds a MineTimer shortcut to your personal Startup folder. Turning it off removes that shortcut. To move the EXE, switch this off before moving, then switch it back on from the new location.

Choose one action under **When MineTimer opens**. It applies to both manual launches and Windows sign-in launches.

- **Off** waits for you to start mining.
- **Scheduled** follows the saved start and end times. MineTimer starts immediately inside those hours or waits until the next start.
- **Whole day** starts mining as soon as MineTimer opens, even during high-cost hours.

For automatic overnight mining, set the trusted launcher and the daily times on the dashboard, then enable Start with Windows and select Scheduled. Save also stores the dashboard's current launcher and hours. A missing or invalid launcher stops automatic mining and shows an error. Changing the dashboard mode for a session does not change the opening preference. Stop all ends this session. To turn off automatic mining on subsequent launches, choose Off and save.

## GPU power limit

1. Open **Settings → GPU power limit → Manage** and check the selected GPU. MineTimer uses the higher of the driver ceiling and the factory default as its upper limit, subject to the GPU's hard write constraints. For example, a 175 W ceiling and an 80 W factory default allow up to 175 W. Reset still selects 80 W.
2. Click **Edit power limit**, enter watts within the displayed range, then select **Apply limit**. Windows may ask for administrator approval. The helper rechecks the selected device and its limits. It does not launch the miner.
3. To restore the factory value, choose **Edit power limit → Use default power limit → Apply limit**. This restores the manufacturer's default, even if you previously used a different custom value.

An applied limit affects that GPU across all apps. It remains after you stop mining or quit MineTimer. A driver restart, a reboot, another tuning app or a launcher command can change it. MineTimer does not reapply limits automatically. Check the confirmation after applying. Some laptop firmware blocks writes or does not report a configured value. If the driver cannot provide the factory bounds, editing is disabled.

## Launcher status

The green **File found** badge means the selected launcher exists and has a supported type. It cannot verify mining settings or any other files the launcher calls. **Not found** means the path is missing or unavailable. **Invalid file** means the file exists but cannot be used as a launcher. Edit the path or click Browse to update the badge. MineTimer also rechecks every five seconds while its window is visible.

The 24-hour dial runs clockwise from midnight at the top. Its colored arc shows the scheduled hours, with the duration in the center. While idle in Scheduled mode, drag the purple dot for start, the cyan dot for end, or the colored arc to move both together in five-minute steps. Press Esc during a drag to undo it. For one-minute precision, click the hour or minute, then type or use the up and down arrows. The left and right arrow keys switch between hours and minutes.

## Controls

- **Scheduled / Whole day** selects the mode. While idle, changing the mode does not launch anything. When a schedule is active, switching to Whole day immediately starts or continues mining, even during expensive hours. Switching back to Scheduled immediately applies your saved hours and cancels any manual override. It stops mining outside the selected window.
- In **Whole day**, click **Start mining** to run continuously through midnight and the usual end time. Stop all or Quit ends the run. The last mode you ran is remembered. The opening preference in Settings controls the next launch.
- **Start schedule** starts now if already inside the daily window. Otherwise it waits for the next start time.
- **Start mining now** starts immediately, even outside scheduled hours, and runs to the next end time. At 15:00 with a 23:00–07:00 schedule it runs until 07:00 tomorrow, stops, then starts again at 23:00. At 03:00 it runs until 07:00 today. At exactly 07:00 the next end is tomorrow.
- **Stop all** immediately ends the launcher and its child processes, and turns off the schedule. Use it before editing settings. It leaves unrelated programs alone. The app uses a Windows job object and force-stops the process tree, so shutdown commands in a batch file may be skipped. Keep unrelated programs out of the launcher. Do not launch the miner via a separate service, elevation prompt, or scheduled task.
- **Minimize or close** keeps MineTimer in the system tray. Double-click its clock to reopen. Right-click for Stop or Quit. Quitting ends the managed run and schedule.
- The PC must stay awake and signed in to mine. The app checks the clock after waking. It does not wake the PC. For unattended restarts, enable Start with Windows and choose an automatic mining option. You must still sign in. If the launcher exits early, the schedule turns off and reports the error.

## Readings

The wattage after the GPU name is the currently enforced NVIDIA power limit rounded to whole watts. It refreshes with the visible mining dashboard and on window activation. If unavailable the badge shows a dash. GPU power shows the actual draw.

**CPU power** and **CPU temperature** can be switched independently in Settings. Save to update the dashboard. Temperature starts hidden. Hidden CPU readings are skipped. For temperature and for power when Windows does not report it, MineTimer checks a running LibreHardwareMonitor or OpenHardwareMonitor through WMI. The monitor must expose a CPU sensor. Package temperature is preferred, with the hottest available core as fallback. A dash means no reading. MineTimer installs no monitoring drivers.

- **CPU power** shows processor package watts for the whole computer's CPU workload. It uses Windows Energy Meter RAPL package counters where available. It excludes unrelated system components such as the display and discrete graphics card. The value refreshes with the other readings during a visible run. A dash indicates no available reading.

- Speed comes from SRBMiner's total Hashrate line, for example `Hashrate 54.57 TH/s`. Reports may take a minute. A dash means no recent reading. Launcher running only confirms a process is alive. Check your pool for accepted shares.
- If speed stays blank, stop the schedule and use **Options** to select the miner's own log file. The miner must be configured to write it. For SRBMiner you can add `--log-file miner.log --hashrate-report-interval 30` to its existing arguments if logging is not already enabled. Select that same file in MineTimer. Only new text is monitored. No web API or network port is required.
- **Detected** shows the installed NVIDIA card and its total VRAM. **In use** means the NVIDIA driver reports a process from the launcher on that GPU. When several GPUs match, click the GPU badge to cycle between them. Without a confirmed match the badge stays on Detected and you can inspect the available cards. The badge changes the display only.
- During a run the dashboard shows the selected GPU's VRAM in use and total capacity, temperature, and power. These are whole-card readings including other apps, refreshed about every five seconds while visible. Speed is the miner's combined total. Unavailable sensors show a dash.
- No third-party miner is bundled. Settings are stored under `%LOCALAPPDATA%\MineTimer\schedule.dat`. To reset, quit and delete that file.

## Source package

Build with Windows PowerShell or PowerShell 7 on x64 Windows using the installed .NET Framework compiler. Run `.\build.ps1` from the source folder. The build places MinerTimer v4.0.exe beside the script. Use the -Stage switch to build into work while MineTimer is open. The work folder contains temporary build and test files. Use `.\build.ps1 -Test` for the sample launcher, mock speed, scheduling, UI, tray, and process ownership checks. Use `.\build.ps1 -MeasureIdle` for the tests plus a short tray resource measurement. Set the environment variable MINETIMER_GPU_TEST to 1 before testing to also check NVIDIA process matching with an idle CUDA context. Tests use a local simulated miner. No wallet or pool is needed.

