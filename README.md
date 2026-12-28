# AIOStreams Desktop Filters

**Windows · Community preview 0.1.0 · Unofficial**

Filter Discover and collection grids by release year and minimum rating. Sort by **Top rated**, **Newest**, **Oldest**, **A–Z** or **Z–A**. Choose **Reset** for the original order. This is a local interface patch for AIOStreams Desktop. It leaves the server, playback settings and account alone.

## Install

1. Use the Windows per-user version of AIOStreams Desktop. The expected folder is `%LOCALAPPDATA%\Programs\AIOStreams Desktop\current\web`.
2. Have [Node.js](https://nodejs.org/) 22 or newer on your PATH, Windows Script Host and Task Scheduler enabled. There are no npm dependencies. If your organization blocks scripts, respect its settings.
3. Extract the whole ZIP to a separate folder. Review the source before running it. Close Desktop, open **Filters.cmd** and press **I** as your usual Windows user. The package is unsigned.
4. Wait for **Verified AIOStreams Desktop Filters**. Reopen Desktop normally and open a catalog. The extracted folder can now be moved or deleted.

For terminal users, run `node setup.cjs install`, `node setup.cjs status` or `node setup.cjs remove` from the extracted folder.

## Using the filters

- A rating of **8+** keeps titles with an IMDb score of at least 8/10, using the community score when IMDb is unavailable. Missing scores are excluded by a minimum rating. Date sorting uses release year.
- Filters work on loaded titles. **Partial** means more pages are available. The first scan requests roughly 300 titles. **Load more** requests up to about 1,000 additional titles, in page increments. **Pause** lets the current page finish. **Retry page** retries a failed request. Reordering during loading is expected.
- Loading pages uses your existing catalog connection and can increase traffic. Completeness depends on the server. Stock Jellyfin Discover keeps its built-in controls.

## Automatic repair and privacy

The installer copies its helper to `%LOCALAPPDATA%\Programs\AIOStreams Desktop Filters`. It uses your existing Node executable. For versioned WindowsApps runtimes it saves a local copy of node.exe so updates to another app do not break the scheduled task.

A limited, per-user Windows task named **AIOStreams Desktop Filters - <username>** runs a short local check once a minute while you are signed in, including when Desktop is closed. It uses no stored password. It checks local files only and never downloads updates or sends telemetry. The ZIP contains no Desktop bundle, profile, login data or Node binary.

On a compatible build, the helper verifies the shapes of both catalog components and checks UI bindings, creates a separate patched script, checks JavaScript syntax and switches the script reference in index.html. The original Desktop script remains intact. Repeating the check also fixes a missing or damaged patched copy. Other patches to the same files may conflict.

After a Desktop update, allow a minute. If Desktop already reopened before repair, fully exit and reopen it once. No forced restart occurs. This tool does not update itself.

**Tested reference** — Windows Desktop 0.32.2-nightly.202612252150. Tests cover renamed bundles and symbols, damaged copies, rollback and incompatible layouts. Other builds are best effort. Structural changes can require a new filter release. An unfamiliar layout is left untouched. The checks cannot guarantee correct rendering on every future build.

## Status and removal

Open **Filters.cmd** and press **S**. You can also use the installed copy in the helper folder. The timestamp in status.txt records the last *change* in status. Task Scheduler shows the last run. A result of 0 means the check completed successfully.

- **Repair skipped** — let Desktop finish updating and check again. If the layout is unsupported, keep the stock app and report the build number and error text.
- **Task verification failed** — the filter may be installed without automatic checks. Press **R** to revert. Check that Windows Script Host and Task Scheduler are available before retrying.
- **Blank screen or unwanted behavior** — close Desktop, press **R** in Filters.cmd, then reopen Desktop. Removal disables repair first, unregisters the task and restores the original script reference. If Desktop's original files are missing, repair or reinstall Desktop through its normal installer.
- **Manual recovery** — if Node is unavailable, disable the named task in Task Scheduler first. Restore Node and use **R**, or reinstall Desktop to restore its stock files.

For feedback include the Desktop version, Windows version, catalog type, steps and the brief error. Remove personal paths and never share passwords, tokens, manifest URLs or full application logs.

## Development

On the reference build, run `node updates.test.cjs` to exercise upgrades on temporary copies. After installing, run `node test.cjs` for text-only tests of both grids with mock data. Before wider distribution, check the actual interface on a test profile, including keyboard navigation, changing a genre, loading more results, reset and uninstall. No public release or endorsement by the Desktop project is implied.
