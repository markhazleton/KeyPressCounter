---
id: activity-counting-and-logging
type: architecture
title: Activity Counting and Logging
appliesTo:
  - Counter.cs
  - ActivityStatistics.cs
  - DailySummaryLog.cs
  - AppConfig.cs
  - UserIdleDetector.cs
  - CustomApplicationContext.cs
  - StatsForm.cs
  - StatsForm.Pages.cs
  - tests/KeyPressCounter.SmokeTests/ActivityStatisticsTests.cs
---

# Activity Counting and Logging

The desktop hooks record aggregate keystroke and mouse-click counts. Windows
idle detection can suppress increments and activity log writes. The activity
timer closes a sample on each tick, including when the write is suppressed.
Accumulated events still contribute to that sample. An empty filtered interval
breaks the consecutive empty interval streak.

The dashboard and activity log calculate peak events per minute by multiplying
the largest completed sample by 60 and dividing by the configured interval in
seconds. The dashboard and daily log calculate the longest time without clicks
from consecutive eligible empty mouse samples, using the same interval. Totals
include counted inputs since the last reset, including the open sample.

A reset from the tray menu or the dashboard clears both counters, including any
open sample and idle streak.

While the dashboard is open, it derives per-second and last-minute counts from
changes in the running totals, sampled once a second. These views exist only in
the window; they are not logged and do not change the counters. A drop in a total
means the counters were reset, and the new total counts as that second's change.
At local midnight, the daily timer snapshots and clears both counters under
the same lock used by the hook callbacks. The summary is dated for the completed
day, and its average uses the number of minutes in that local calendar day.
Disk writes run after the snapshot, so inputs arriving during a write stay in
the new period. Failed entries are retained in memory and retried in order at
the next rollover for as long as the app remains open.

Activity intervals accept positive whole seconds through 2,147,483, within the
timer's millisecond limit. Idle thresholds accept positive whole seconds through
4,294,967, within the unsigned Windows tick range. An out-of-range setting falls
back to 60 seconds for activity sampling or 300 seconds for idle detection.
Other valid settings in the same JSON object are preserved.
