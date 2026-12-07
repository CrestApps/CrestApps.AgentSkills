# Contact Center Workflows

The Workflows bridge is not a feature. Enable `OrchardCore.Workflows` alongside Contact Center and the event activity appears; each task also requires the capability that owns its service, so it only shows in the designer when it can run. Every activity is in the **Contact Center** category. The Subject Flow remains the primary completion logic; use workflows to enrich or react, never to bypass queues, reservations or `IActivityDispositionService`.

## Contact Center Event

`ContactCenterEvent` starts or resumes a workflow when a domain event is published. **Event type** is a grouped picker of every canonical event, or **Any event type**. Outcomes are **Matched** and **Ignored**.

- As a **start** activity it starts a workflow only for a matching event type (`CanExecute`), so no finished instance is saved for every heartbeat or presence change. A workflow already waiting on the activity still resumes and can take **Ignored**.
- The bridge keeps a per-tenant snapshot (`ContactCenterWorkflowSubscriptions`) of the event types enabled workflows listen for, refreshed when a workflow type is saved or deleted and at least every minute. An event type no workflow listens for is skipped before the deduplication row or any workflow query. Prefer a specific **Event type** over **Any event type**, which subscribes to every event.

The workflow input carries `EventType`, `InteractionId`, `AggregateType`, `AggregateId`, `ActorId`, `ActorType` (agent, supervisor, workflow, provider or `system`), `AgentId`, `AgentUserId`, `AgentUserName`, `SourceComponent` and `Data`. Read the agent the change is about from `{{ Workflow.Input.AgentUserId }}` or `{{ Workflow.Input.AgentUserName }}`, not `ActorId`. When the payload names no agent, `IContactCenterEventAgentResolver` reads them from the call: the agent a Power or Progressive dial reserved, or the agent a Predictive call was connected to (empty for a Predictive call nobody answered).

| Event | `Data` payload | Notable properties |
|---|---|---|
| `DialerAttemptCompleted` | `CallLifecycleEventData` | `Outcome` (`Answered`, `NoAnswer`, `Busy`, `AnsweringMachine`, `NotInService`, `Rejected`, `Failed`), `PhoneNumber`, `ActivityItemId`, `CampaignId`, `HangupCause` |
| `DialerLiveAnswered` | `CallLifecycleEventData` | `InteractionId`, `AgentId`, `QueueId`, `Details.dialerProfileId` |
| `DialerCallAbandoned` | `CallLifecycleEventData` | `Reason` (`agent_leg_failed`, `agent_connect_failed`, `agent_unavailable`, `agent_connected_late`, `customer_hung_up_waiting`), `DurationSeconds` |
| `ActivityDispositionApplied` | `ActivityDispositionEventData` | `ActivityItemId`, `DispositionName`, `Outcome`, `Source` (`Agent`, `AI`, `Provider`, `Workflow`, `System`), `CampaignId`, `PhoneNumber`, `Attempts`, `CompletedById` (empty when the system applied it), `AgentUserId` (the agent who took the call or, on an automated dial, the agent the dialer held for it; otherwise the agent who applied it) |
| `RoutingDecisionMade` | `ActivityRoutingDecisionEventData` | Identical failed repeats are coalesced; read `OccurrenceCount` and `LastSeenUtc` |

Other event families include interactions, offers (`OfferAccepted`), agents (`AgentPresenceChanged`, `AgentSignedIn`), calls (`CallConnected`, `CallEnded`), callbacks (`CallbackRequested`), recording (`RecordingDisclosed`, `RecordingDenied`, `RecordingAutoResumed`), supervision, secure capture and shared voicemail. Event names are constants in `ContactCenterConstants.Events`.

## Tasks

| Task | Class | Owning feature | Outcomes |
|---|---|---|---|
| **Set Agent Presence** (User, Status, Reason) | `SetAgentPresenceTask` | Agents | Done, Failed. `Reserved`, `Busy` and `WrapUp` are rejected |
| **Enqueue Activity** (Activity, Queue, Priority) | `EnqueueActivityTask` | Queues | Done, Failed (missing queue or activity) |
| **Hand Off to Live Agent** (Activity, Queue, Reason, Summary) | `TransferToAgentTask` | Queues | Connected, Waiting In Queue, Callback Scheduled, Failed |
| **Schedule Callback** (Destination, Delay, Campaign, Queue, Contact) | `ScheduleCallbackTask` | Dialer | Done, Failed |
| **Schedule Dialer Retry** (Activity, Delay minutes) | `ScheduleDialerRetryTask` | Dialer | Scheduled, Exhausted, Failed |
| **Start Call Recording** / **Stop Call Recording** (Interaction) | `StartCallRecordingTask`, `StopCallRecordingTask` | Call Recording | Done, Indeterminate, Failed |
| **Place Call or Send Message** (Activity) | `StartOmnichannelActivityTask` | Contact Center | Done, Already Started, Failed |
| **Find Agent Numbers** (User name) | `FindAgentNumbersTask` | Contact Center + `CrestApps.OrchardCore.Omnichannel.ChannelEndpoints` | Done, NotFound. Writes `Workflow.Output.AgentPhoneNumber` and `AgentSmsNumber` |

Each activity editor puts its fields on a **Settings** card (`.Location(l => l.Zone("Content", "1").Card(S["Settings"], "10"))`). Text inputs accept Liquid, for example `{{ Workflow.Input.InteractionId }}` or `{{ Workflow.Input.Data.ActivityItemId }}`.

- **Indeterminate** means the provider may have changed recording state but the outcome could not be observed; branch to reconciliation or alerting.
- When the sending address is at its limit or paused (email), **Place Call or Send Message** reschedules the activity for the automated pass and ends on **Done**; when the destination is refused for good (a suppressed or bounced address), it cancels the activity with its terminal reason and ends on **Failed**.
- **Already Started** prevents a duplicate call when a workflow fires twice or races the periodic automated-activities pass; only `NotStated` or `Scheduled` activities start. **Place Call or Send Message** skips the checks the automatic pass runs first (opt-out, numbers not in service, do-not-call lists, calling window), so use it only for contacts already cleared.
- **Hand Off to Live Agent** escalates an automated (AI) conversation through `IOmnichannelHandoffService`; without a queue it uses the subject flow's handoff queue. It never touches a call a human is on.
- **Schedule Dialer Retry** queues the next attempt in the same campaign and profile, honoring max attempts; a shorter delay than the profile's retry delay is raised to it.
- To text a customer after a call (for example a dialer **No Answer**), start on **Activity disposition applied** and set **Find Agent Numbers** > **User name** and **Send Text Message** > **Agent** to `{{ Workflow.Input.Data.AgentUserId }}` (or the input's `AgentUserName`), with **From** `{{ Workflow.Output.AgentSmsNumber }}` and **To** `{{ Workflow.Input.Data.PhoneNumber }}`. Do not use `CompletedById`: when a Power dial reaches an answering machine the system applies the disposition, `CompletedById` is empty and the text and the reply would belong to no agent.
- **Send Text Message** belongs to the SMS messaging feature (`CrestApps.OrchardCore.Omnichannel.Messaging.Sms`), not Contact Center, though the designer lists it in the **Contact Center** category; see the Omnichannel messaging skills. A text sent without an agent belongs to nobody; a messaging routing rule (**Messaging > Routing Rules**) can assign the conversation when the contact replies. Its optional **Campaign** field (a Liquid expression, `Campaign` in the activity) records the campaign on the messaging conversation so replies route by campaign; left empty it uses `{{ Workflow.Input.Data.CampaignId }}`, the campaign of the activity a Contact Center event names.
- To set a field on the contact after a call (for example a "texted once" flag), use **Update Contact** (`UpdateContactTask`, category **Omnichannel CRM**, see `orchardcore-omnichannel-management`) rather than Orchard Core's **Update Content Item**, which validates required fields and fails on contacts loaded without them.

## Deliberately Excluded

- **Transfer a live call**: transfers are authorized against the initiating agent's `ClaimsPrincipal` (`IContactCenterTransferService`); a background workflow has none.
- **Assign work to a specific agent**: assignment belongs to routing. Use **Enqueue Activity** and let routing honor presence, skills, entitlements and reservations.

## Example: record connected campaign calls

```json
{
  "steps": [
    {
      "name": "WorkflowType",
      "data": [
        {
          "WorkflowTypeId": "cc-record-connected",
          "Name": "Record connected calls",
          "IsEnabled": true,
          "IsSingleton": false,
          "DeleteFinishedWorkflows": true,
          "Activities": [
            {
              "ActivityId": "evt",
              "Name": "ContactCenterEvent",
              "X": 0,
              "Y": 0,
              "IsStart": true,
              "Properties": { "EventType": "CallConnected" }
            },
            {
              "ActivityId": "rec",
              "Name": "StartCallRecordingTask",
              "X": 300,
              "Y": 0,
              "IsStart": false,
              "Properties": { "InteractionId": "{{ Workflow.Input.InteractionId }}" }
            }
          ],
          "Transitions": [
            { "SourceActivityId": "evt", "SourceOutcomeName": "Matched", "DestinationActivityId": "rec" }
          ]
        }
      ]
    }
  ]
}
```

Building workflows in the designer is easier than hand-writing activity properties; export from the designer to get exact property names. JSON schemas for the Contact Center workflow activities ship with the CrestApps Recipes feature (see `orchardcore-crestapps-recipes`).

## Code Alternative

For logic that must not depend on Workflows, implement `IContactCenterEventHandler` (see the SKILL.md sample). Declare a stable `HandlerId` and an honest `ContactCenterHandlerReplaySafety`:

| Value | Meaning |
|---|---|
| `NaturallyIdempotent` | Repeating the effect converges (logging, idempotent upserts) |
| `DeduplicatedByEventId` | Reserve a durable `(HandlerId, EventId)` marker in the same transaction as the effect |
| `GuardedByDurableStore` | A downstream unique constraint or compare-and-set makes replay safe |
| `Unspecified` | Rejected at registration |

The Workflows bridge itself uses event-id deduplication, so a redelivered event never starts a duplicate workflow.
