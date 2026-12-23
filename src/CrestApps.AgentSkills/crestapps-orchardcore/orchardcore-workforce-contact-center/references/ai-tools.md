# AI tools and agents

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

The **Workforce planning agent** (`workforce-planning-agent`) carries them.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `addAdherenceException` | Records an exception for an agent (day, start and end, reason, note) so that time doesn't count against them. | Write | `ManageWorkforceAdherence`, for managed teams |
| `closeIntradayOffer` | Closes an offer so no more workers can take it. | Write | `ManageWorkforceForecasts` |
| `createWorkersForAgents` | Creates a worker for every contact center agent with a user who has none, optionally in a team (by name or ID), as the Contact Center Agents page's Create workers button does, and returns how many were created. | Write | `ManageWorkers` |
| `deleteAdherenceException` | Deletes an exception, so the time counts against the agent again once the day is saved. | Destructive | `ManageWorkforceAdherence`, for managed teams |
| `getAdherenceDay` | Gets an agent's adherence for a day. | Read | `ViewWorkforceAdherence`, for managed teams |
| `getCapacityPlanProjection` | Gives a capacity plan's week-by-week projection: the workload, the full-time agents needed, available and in training, the gap, and the first and worst weeks the plan runs short. | Read | `ManageWorkforceForecasts` |
| `getContactCenterTimeStages` | Gets which Time Tracker stage each agent state (except Offline) and each enabled not-ready reason is recorded in, and the stages that can be chosen. | Read | `ManageTimeTrackerSettings` |
| `getForecast` | Gets a forecast one day at a time. | Read | `ManageWorkforceForecasts` |
| `getIntradayStatus` | How a day is going against its forecast, for a planning group. | Read | `ManageWorkforceForecasts` |
| `listAdherenceExceptions` | Lists the adherence exceptions of every team (or one team and its sub-teams), newest first, or one worker's exceptions over up to 92 days, with the time, reason, note and who recorded each. | Read | `ViewWorkforceAdherence`, for managed teams |
| `listForecasts` | Lists the forecasts of a planning group or of all, newest first, with their dates, model, status (draft, active or superseded), number of adjustments and accuracy against history (MAPE and WAPE per model). | Read | `ManageWorkforceForecasts` |
| `postIntradayOffer` | Offers voluntary overtime or voluntary time off to the planning group's team for a time range and a number of places. | Write, asks | `ManageWorkforceForecasts` |
| `reforecastIntraday` | Rescales the rest of the day's active forecast from how the day has gone so far and staffs it again (the team's coverage follows), as the page's Reforecast button does, and returns the factor used. | Write | `ManageWorkforceForecasts` |
| `saveContactCenterTimeStages` | Sets the stage of the agent states and reasons given (stage by ID or name; empty stops tracking a state, or makes a reason use its state's stage). | Write | `ManageTimeTrackerSettings` |
| `workforceForecastSummary` | The active forecast of each planning group for a day: contacts, handle time, agent hours and the peak. | Read | `ManageWorkforceForecasts` |
| `workforceOutOfAdherence` | The agents scheduled now and those out of adherence, with minutes out. | Read | `ViewWorkforceAdherence`, for managed teams |

Each tool comes with the feature it works on (Forecasting, Intraday, Adherence, Time Tracker). Planning groups, capacity plans, forecast events and adherence rule sets are read with the generic record tools (`planningGroup`, `capacityPlan`, `forecastEvent`, `adherenceRuleSet`).
