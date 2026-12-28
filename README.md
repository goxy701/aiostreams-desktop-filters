# AIOStreams Desktop catalog filters

Windows Desktop 0.32.2-nightly.202612252150 only. The installer checks the original script hash, creates a local modified copy and switches the startup page to it. The original script stays intact. Launch Desktop normally. No extra service, credentials or login task is required.

In Discover or a collection grid, choose a year, minimum rating and sort order. Top rated uses IMDb when present and falls back to CommunityRating. Newest and Oldest use the release year. Reset restores the server order. Stock Jellyfin Discover retains its native controls.

Filters apply to loaded titles. With a filter active, Desktop requests pages up to about 300 titles automatically. Load more requests up to another 1,000 at a time. Pause stops after the current page. The server determines what pages and metadata are available. The list may reorder as more results arrive.

## Install or undo

Use Node.js 24 from this directory. Fully exit and reopen Desktop after installing or removing.

```powershell
node install.cjs
node install.cjs check
node test.cjs
```

Run `node install.cjs remove` to restore the original script reference. Desktop updates may replace the patch. A changed application bundle requires a compatibility review.

Tests run both installed grid functions with mock data and hooks. They do not launch Desktop. This patch leaves playback, stream preferences and server settings alone.
