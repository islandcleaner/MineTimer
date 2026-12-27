# MineTimer 4.0

[![Download Latest Release](https://img.shields.io/badge/Download_Latest_Release-238636?style=for-the-badge&logo=github&logoColor=white)](https://github.com/islandcleaner/MineTimer/releases/latest)

Schedule SRBMiner-MULTI on Windows. Pick a daily time window, start a session manually, or let it run all day. MineTimer starts idle by default.

<img src="dashboard.png" width="540" alt="MineTimer 4.0 in dark mode with an eight-hour overnight schedule from 23:00 to 07:00">

## What you can do

- Set an overnight schedule, such as 23:00 to 07:00.
- Check hashrate, temperature, power draw and memory use where supported.
- Compare mining history by hour or day.
- Test power limits on supported NVIDIA GPUs.
- Stop the managed session from the system tray.

## Get started

You need Windows 10 or 11 (64-bit), .NET Framework 4.8 and a separate copy of SRBMiner-MULTI.

1. Open **MinerTimer v4.0.exe**. If you downloaded the source, follow the [build instructions](GUIDE.md#source-package) first.
2. Click **Browse** and select your trusted miner or launcher script.
3. Check your pool and public payout address in **Options**. Never enter a private key or recovery phrase.
4. Choose **Scheduled** and set your hours, then click **Start schedule**.

Keep the PC awake and signed in. Closing the window sends MineTimer to the tray. Choose **Stop all** to stop mining and turn off the schedule.

See the [user guide](GUIDE.md) for configuration, power controls and troubleshooting.

## License

MineTimer is distributed under the [MIT License](LICENSE). SRBMiner-MULTI is distributed separately under its own terms.
