# AI tools and agents

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

| Agent | For |
| --- | --- |
| **My work agent** (`my-work-agent`) | A worker's own shifts, time off, open shifts and clock |
| **Workforce scheduling agent** (`workforce-scheduling-agent`) | Schedules, draft and published shifts, open shifts |
| **Workforce requests agent** (`workforce-requests-agent`) | Time-off requests, balances, policies and shift trades |
| **Time and attendance agent** (`time-and-attendance-agent`) | Timesheets, punches, attendance and predictability pay |

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `addTimesheetLine` | Adds a manual line (pay code, hours on a day, note) to an open, sent back or reopened timesheet. | Write, asks | `ApproveTimesheets`, for managed teams |
| `adjustTimeOffBalance` | Writes a correction, opening balance, carry-over, grant with a last day, or payout to a worker's ledger. | Destructive | `AdjustTimeOffBalances`, for managed teams |
| `assignTimeOffPolicy` | Assigns a policy to a worker alone from and to a day, or takes the worker's own assignments of it away. | Write | `ManageTimeOffPolicies` |
| `cancelOpenShift` | Cancels an open or claimed shift so it can no longer be claimed. | Write | `ManageWorkforceOpenShifts`, for managed teams |
| `changePublishedShift` | Changes a shift on the published schedule now: new times, another worker, or removal, with a reason and whether the worker asked for it. | External | `ManageWorkforceSchedules`, for managed teams |
| `claimOpenShift` | Claims an open shift for the user, or withdraws the user's claim. | Write | `UseWorkforcePortal` |
| `createShiftSchedule` | Starts a draft schedule for a team from a day for 1 to 12 weeks (2 by default), with an optional name. | Write | `ManageWorkforceSchedules`, for managed teams |
| `createShiftTrade` | Offers a worker's published shift to a colleague, to anyone on the team, or in a swap for one of the colleague's shifts, on the worker's behalf. | External | `ApproveWorkforceShiftTrades`, for managed teams |
| `decideAttendanceException` | Confirms up to 20 exceptions, which adds their points, or excuses them with a note. | Write | `ApproveTimesheets`, for managed teams |
| `decideOpenShiftClaim` | Gives an open shift to a worker (one who claimed it or any eligible worker), or declines a worker's claim with a note. | External | `ManageWorkforceOpenShifts`, for managed teams |
| `decidePredictabilityPay` | Approves up to 20 entries, so they are paid with the worker's timesheet, or waives them with a reason. | External | `ApprovePredictabilityPay`, for managed teams |
| `decidePunchCorrection` | Approves or declines a worker's waiting request to add or correct a punch; approving adds the punch. | Write, asks | `ApproveTimesheets`, for managed teams |
| `decideShiftTrade` | Approves, declines (with a note) or cancels a trade, or accepts or rejects it for the other worker. | External | `ApproveWorkforceShiftTrades`, for managed teams |
| `decideTimeOffRequest` | Approves, declines or cancels up to 20 requests, with a note to the worker. | External | `ApproveTimeOff`, for managed teams |
| `decideTimesheet` | Approves up to 20 timesheets, sends them back to the worker with a reason, or reopens approved ones (a locked timesheet can't be reopened). | External | `ApproveTimesheets`, for managed teams |
| `deleteDraftShift` | Removes a shift from a draft schedule. | Write | `ManageWorkforceSchedules`, for managed teams |
| `deleteShiftSchedule` | Deletes a schedule that was never published, with its draft shifts. | Destructive | `ManageWorkforceSchedules`, for managed teams |
| `fillShiftSchedule` | Fills a draft schedule from the team's rotations, by copying another schedule of the team, or with the auto-scheduler against the coverage requirements (20 seconds by default, at most 30). | Write | `ManageWorkforceSchedules`, for managed teams |
| `getShiftSchedule` | Gets a schedule with its shifts, coverage and problems. | Read | `ManageWorkforceSchedules`, for managed teams |
| `getTimesheet` | Gets one timesheet, by ID or by a worker and a day in the period: each day's punches, lines and exceptions, the totals by pay code, the pending punch corrections and the pay codes a line can use. | Read | `ApproveTimesheets`, for managed teams |
| `getWorkerTimeClock` | Gets a worker's time clock policy, whether they have a kiosk PIN and whether it is locked after wrong tries (never the PIN), whether they are clocked in, and their attendance points. | Read | `ManageWorkers`, for managed teams |
| `getWorkerTimeOff` | Gets a worker's balances per policy (earned, booked, pending, expiring, available), the policies that apply, the ones assigned to the worker alone, and the 20 latest ledger entries. | Read | `ApproveTimeOff` or `AdjustTimeOffBalances`, for managed teams |
| `listAttendanceExceptions` | Lists attendance exceptions filtered by team, worker, kind, status (open by default) and dates, with each worker's current attendance points. | Read | `ApproveTimesheets`, for managed teams |
| `listLaborRuleOverrides` | Lists the labor rule overrides recorded, newest first: the rule and its rule set, the worker and team, the problem, who overrode it, when and why. | Read | `ManageLaborRules`, for managed teams |
| `listMyOpenShifts` | Lists the open shifts of the user's own teams from today, soonest first, with whether the user has claimed each and, when not, why they couldn't take it. | Read | `UseWorkforcePortal` |
| `listOpenShifts` | Lists open shifts filtered by team. | Read | `ManageWorkforceOpenShifts`, for managed teams |
| `listPredictabilityPay` | Lists predictability pay entries filtered by team, worker and status (to decide by default), with the change that caused each, the notice given, the hours owed and the shift's start in the team's time. | Read | `ApprovePredictabilityPay`, for managed teams |
| `listShiftSchedules` | Lists the schedule periods of every team (or one team and its sub-teams), newest first, with team, dates, name, status and when they were published. | Read | `ManageWorkforceSchedules`, for managed teams |
| `listShiftTrades` | Lists shift trades and giveaways filtered by team, worker (offered by or to) and status, with both shifts and, for a trade waiting for approval, the rule problems of the worker taking the shift. | Read | `ApproveWorkforceShiftTrades`, for managed teams |
| `listTimeOffRequests` | Lists time-off requests, filtered by team (with its sub-teams), worker, status and dates, with the days asked for and, for a waiting request, the balance left. | Read | `ApproveTimeOff`, for managed teams |
| `listTimesheets` | Lists timesheets filtered by team (with its sub-teams), worker, status, pay period calendar and period start, with total and worked hours and open exceptions. | Read | `ApproveTimesheets`, for managed teams |
| `postOpenShift` | Posts a shift nobody has for a team, on a day and times or from a shift template (its times, breaks and required skills); breaks can be given as `HH:mm-HH:mm Activity`. | Write, asks | `ManageWorkforceOpenShifts`, for managed teams |
| `prepareTimesheets` | Creates the timesheets of the pay period a day falls in for the workers of every team (or one team and its sub-teams) who have none yet, up to 500, as the page's Prepare button does. | Write | `ApproveTimesheets`, for managed teams |
| `publishShiftSchedule` | Publishes a schedule: shifts go on the team calendar, workers are notified, and shifts nobody has are offered as open shifts. | External | `PublishWorkforceSchedules`, for managed teams |
| `removeTimesheetLine` | Removes a manual line from an open, sent back or reopened timesheet. | Destructive | `ApproveTimesheets`, for managed teams |
| `removeTimesheetPunch` | Removes a punch, with a reason that is kept; the original stays in the punch history. | Destructive | `ApproveTimesheets` and `EditPunches`, for managed teams |
| `saveDraftShift` | Adds a draft shift, or changes one (only the values given change): the worker or nobody, day, start and end, template (optionally with its times and breaks), breaks and notes. | Write | `ManageWorkforceSchedules`, for managed teams |
| `saveTimesheetPunch` | Adds a missing punch to a worker's timesheet or corrects one, with a reason that is kept. | Write, asks | `ApproveTimesheets` and `EditPunches`, for managed teams |
| `workforceExplainViolations` | Explains the labor rule problems of a draft schedule (**Explain schedule problems**). | Read | managers and schedulers of the team |
| `workforceFindCover` | Finds cover for a shift (**Find cover**): the colleagues in the same team who can take it, and why the others can't. | Read | managers and schedulers of the team |
| `workforceMySchedule` | The person's own shifts for the coming days. | Read | Any signed-in user, for their own data |
| `workforceRequestTimeOff` | Asks for time off for the person. | Write | `RequestTimeOff` |
| `workforceTimeOffBalance` | The person's own time-off balances. | Read | Any signed-in user, for their own data |
| `workforceWhoIsWorking` | Lists who is on shift now in every team, or in the team named, and whether they are clocked in (**Who is working**). | Read | managers and schedulers of the team |

"Managed teams" are the teams where the caller is a `Manager` or `Scheduler`, with their sub-teams; whoever holds `ManageAllWorkforce` manages every team. A caller who manages only some teams must name a team, worker or record of theirs. Publishing despite rules that need an override also needs `OverrideLaborRules`.

`listMyOpenShifts` and `claimOpenShift` need the My Work portal feature. The other tools come with the feature they work on. Activity codes, shift templates, rotations, coverage, time-off types, policies and allotments, blackout dates, labor rule sets and time clock policies are kinds of the generic record tools (`activityCode`, `shiftTemplate`, `rotation`, `coverageRequirement`, `timeOffType`, `timeOffPolicy`, `timeOffAllotment`, `blackoutPeriod`, `laborRuleSet`, `timeClockPolicy`).
