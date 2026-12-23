# AI tools and agents

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

The **Calendar agent** (`calendar-agent`) works with events and appointments. The **Calendar setup agent** (`calendar-setup-agent`) makes calendars, categories and appointment types. Each needs its own **Access AI agent** permission.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `cancelCalendarEvent` | Cancels an event, or one occurrence of a repeating event. | Write | `AccessCalendars` |
| `createCalendarEvent` | Adds an event to one of the user's calendars, or to their personal calendar when none is named. | Write | `AccessCalendars` |
| `deleteCalendar` | Deletes a calendar the user manages and all its events; refused for a calendar a module manages. | Destructive | `AccessCalendars` |
| `deleteCalendarCategory` | Deletes a category the user may change. | Destructive | `AccessCalendars`, plus `ManageAllCalendars` for a shared category |
| `deleteCalendarEvent` | Permanently deletes an event, the whole series for a repeating event. | Destructive | `AccessCalendars` |
| `findCalendarEvents` | Lists the events on the user's calendars between two times (at most 62 days apart). | Read | `AccessCalendars` |
| `findFreeTime` | Finds times when the user and others are free, optionally together with calendars such as a room (at most 31 days). | Read | `AccessCalendars` |
| `getCalendar` | Gets a calendar the user can read: type, owner, time zone, visibility, overlap limit, room or office details and event types. | Read | `AccessCalendars` |
| `getCalendarEvent` | Gets an event in full, with each attendee's answer, when the user may see its details. | Read | may read that event |
| `getTeamAvailability` | For a Team calendar and a day, each member's busy times and the first times everyone is free. | Read | `AccessCalendars` |
| `listCalendarCategories` | Lists the user's own and the shared event categories. | Read | `AccessCalendars` |
| `listCalendars` | Lists the calendars the user can see. | Read | `AccessCalendars` |
| `moveCalendarEvent` | Moves an event, or one occurrence of a repeating event, to another time. | Write | `AccessCalendars` |
| `resetCalendarFeedAddress` | Makes a new private subscription address (the old one stops working) or removes it, for a calendar the user manages. | Security | `AccessCalendars` |
| `respondToCalendarEvent` | Records the user's own answer to an invitation. | Write, asks | `AccessCalendars` |
| `saveCalendar` | Creates a calendar of a type or changes one the user manages. | Security | `AccessCalendars`, plus `ManageAllCalendars` to choose someone else as owner |
| `saveCalendarCategory` | Creates or changes a category; only a calendar administrator may share one with everyone or change a shared one. | Write | `AccessCalendars`, plus `ManageAllCalendars` for a shared category |
| `shareCalendar` | Replaces who a calendar is shared with (existing users and roles, Anonymous excluded) at free/busy, read, write or manage level. | Security | `AccessCalendars` |
| `updateCalendarEvent` | Changes an event or occurrences of a repeating event. | Write, asks | `AccessCalendars` |

`getTeamAvailability` needs `CrestApps.OrchardCore.Calendars.Teams`, and `resetCalendarFeedAddress` needs `CrestApps.OrchardCore.Calendars.Feeds`.
