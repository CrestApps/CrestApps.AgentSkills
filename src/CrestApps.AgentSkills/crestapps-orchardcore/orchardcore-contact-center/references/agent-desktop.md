# Agent Desktop, Real-Time Hub and Supervisor Dashboard

## Agent Experiences

| Experience | Activates when | What the agent gets |
|---|---|---|
| Soft-phone projection | Voice + Real-Time + Telephony soft phone | **Work** tab (sign in to queues and campaigns), presence dropdown, Contact Center call state and offers inside the soft phone |
| Agent Workspace (**Interaction center → My workspace**) | Agents + Real-Time + Voice + `CrestApps.OrchardCore.Telephony.SoftPhone.Core` | Full-screen desktop: offers, active interaction, customer context, recent activity, completion handoff |
| Docked agent bar | Same as the Agent Workspace | Collapsed presence tab in the admin `Footer` zone of every admin page for users with `ContactCenterSignIntoQueues` |

Soft Phone Core is dependency-only; enable `CrestApps.OrchardCore.Telephony.SoftPhone` (floating widget) or `CrestApps.OrchardCore.Telephony.SoftPhone.Extension` (standalone `/softphone` for the browser extension and desktop app). Agents also need the Telephony soft-phone permission (see `orchardcore-telephony`).

The docked bar holds its own hub connection, so offers reach the agent even when the soft phone runs in another window or the extension. It pops the matched activity's **Complete activity** page (unless the current page has unsaved form changes) and shows **Accept**/**Decline** (or **Dial**/**Skip** for preview). It is not injected on `/softphone`, on front-end pages, or on non-view responses.

- The bar also opens for every call with an activity, a dialer call included: once when the agent is connected and again when the call ends, so **Complete activity** is in view.
- While the agent is reserved, busy or wrapping up and no offer, call or dial shows their work, the state carries `HeldActivity`, the newest open work assigned to them; the bar shows it under **Activity to complete** until it is completed.
- The bar opens a record only for an offer notification whose `userId` is the signed-in user. Queue watchers and supervisors still hear that an offer ended and why, but their copy carries no activity (`autoOpenActivity` on `OfferReceived` and `activityItemId` on `OfferRevoked` go to the owning agent only), so accepting an offer never pulls other admins onto its record. The bar logs `offer-revoked` and `activity-opened` to the browser console.
- After a call ends, the bar offers **Complete activity** only when the agent may complete it. While nobody else holds the activity and it is still open, the agent who handled its last call (answered, ended, naming them; not a machine or a dialer call still waiting for an agent) is granted **Complete activity** by `ContactCenterActivityOwnershipAuthorizationHandler`, even when routing already cleared the owner.
- When the agent is signed in and `phoneOpen` is `false`, the bar warns that no phone is open, links **Open the phone** to `/softphone` (Soft Phone Extension), and polls every 12 seconds until a phone registers.

## Workspace Behavior

- The workspace loads a state snapshot (`GET Admin/contact-center/workspace/state`) and stays current from hub events, re-reading authoritative state after each action.
- Sign-in, sign-out and reconnect run a self-healing pass that reclaims half-cleared offers and stale reservations, then offer any queued voice work waiting for the agent.
- **Accept** posts `Admin/contact-center/voice/offer/accept`; **Decline** posts `.../offer/decline`; sending a ringing call to voicemail posts `.../offer/voicemail`.
- Dialer work (Preview, Power, Progressive) opens the shared Omnichannel **Complete activity** page; inbound work shows the ringing offer first.
- Paced dials keep the agent `Reserved`; the snapshot's `pendingDial` carries `DialAttemptPhase` (`Dialing`, `Screening`, `Connecting`) and `showsProgress`; `activeInteraction` appears once the agent joins, with `autoOpenActivity` set for an automatic dial so a page that missed the join push still opens the record.
- The snapshot carries `DialHoldReservationId`, so the soft phone answers the held dial's leg by itself after a reload or reconnect. On connect the hub reads the agent profile once to join groups; the browser then asks for the snapshot.
- The soft phone rings for one incoming call at a time: a new provider leg (an extension call, a handover) is declined while another call rings or the agent is on a call, except a leg arriving while the agent is answering. A Contact Center offer wins over a leg still ringing, which is declined, not hidden.
- Each platform leg is tied to the first call reported live on it. A call-ended report hangs up only the leg of the call it names (or an untied leg when the ended call was on screen), and an empty active-calls refresh ends only a tied leg whose call left the screen, so a dialer call is no longer dropped right after the agent answers. The server still releases agent legs when a call ends (`ContactCenterAgentLegReleaseHandler`), and the phone reports a `platform-leg-hangup` diagnostic whenever it hangs up a leg on the server's word.
- Submitting a dialer record the dialer already finished (not answered, busy, not in service, or failed at its attempt limit) tells the agent it was already completed instead of claiming it went to another agent.
- Completion goes through `IActivityDispositionService`; a subject flow that requires a disposition blocks completion. An already finished activity cannot be completed twice.
- Presence changes (`POST Admin/contact-center/workspace/presence`) and queued-call recovery run separately, so presence never waits on voice routing.
- Recording controls: `.../workspace/recording/pause`, `.../recording/resume`, `.../recording/disclosed`. Secure capture: `.../workspace/secure-capture/begin` and `.../cancel`.
- **My voicemail greeting** records or uploads MP3, WAV, OGG or WebM up to 20 MB and stores it in the provider's media storage. The page provisions an agent profile on first visit.

## Real-Time Hub

**Contact Center Real-Time** maps `ContactCenterHub` with `SignalRHubRoutes.GetHubPath<ContactCenterHub>()`. Agents connect with `ContactCenterSignIntoQueues` and join their user group plus one group per signed-in queue; supervisors connect with `MonitorContactCenter`, join the supervisor group, and may call `WatchQueue`/`UnwatchQueue`. Groups are qualified by the immutable shell name (`TenantSignalRGroupName`). Agent hub methods include `Heartbeat`, `GetSnapshot`, `SignIn(queueIds, campaignIds)`, `SignOut`, `UpdateMemberships`, `SetPresence(status, reason)`, `SyncQueuedVoiceWork` and `GetCurrentIncomingOffer`; most return an `AgentDesktopSnapshot`. Supervisors also get `SwitchMonitorMode` and `StopMonitoring`. `ContactCenterRealTimeEventHandler` projects the durable event log into `PresenceChanged`, `OfferReceived`, `OfferRevoked` and `QueueStatsChanged`.

Handlers that push to a screen (`ContactCenterRealTimeEventHandler`, the soft-phone and soft-phone transfer handlers) implement `IContactCenterRealTimeEventHandler` (an `IContactCenterEventHandler` marker). As soon as a change commits, they run for every event of that change, in order, before any other handler; each event's full dispatch then skips the ones that completed, and a failed push runs again with the event's other handlers. Implement it only for a cheap, naturally idempotent push, so agents see a connected call's record without waiting for dialer pacing, workflows or metrics.

```html
<script asp-name="contact-center-realtime" at="Foot"></script>
<script at="Foot" depends-on="contact-center-realtime">
    const client = window.contactCenterRealTime.connect({
        hubUrl: '@Html.SignalRHubUrl<ContactCenterHub>()',
        onSnapshot: (snapshot) => { /* restore desktop state */ },
        onPresenceChanged: (n) => { /* n.userId, n.status, n.reason */ },
        onOfferReceived: (n) => { /* show the offer until n.expiresUtc */ },
        onOfferRevoked: (n) => { /* dismiss the offer (n.reason) */ },
        onQueueStatsChanged: (n) => { /* n.queueId, n.waitingCount */ }
    });
</script>
```

Hub conventions: work that changes durable state or group membership runs under `HubConnectionWork.MustComplete`, never the connection token; a connection that cannot be fully registered is aborted so the agent stops looking available. Multi-node requires the Redis backplane (`OrchardCore.SignalR.Redis`) and `OrchardCore.Redis.Lock`; see `orchardcore-signalr`.

## Live Dashboard (Supervision)

**Interaction center → Live dashboard** (`MonitorContactCenter`) shows summary metrics, a tile per queue (waiting, signed-in, available, busy, longest wait, SLA amber and red), an agent board, the dialer banner (`GET Admin/contact-center/dashboard/dialer`, 204 without Paced Dialing) and the **Why isn't this dialing?** card (`.../dashboard/dispatch`). It re-reads state every 10 seconds. A supervisor sees only queues and campaigns on their own agent entitlement record; without one the dashboard is empty.

| Action | Requires |
|---|---|
| **Listen** (`Monitor`), **Whisper**, **Barge**, switch mode, stop | `MonitorContactCenter`, provider capability plus `IContactCenterVoiceMonitoringProvider`; blocked while recording is secure-paused |
| **Message…** (500 characters) | `MonitorContactCenter` |
| **Take over** | `ContactCenterInterveneInCalls`, provider `IContactCenterVoiceSupervisorInterventionProvider`, supervisor has an agent profile |
| **End call…**, **Transfer…** (needs `CallTransfer`), **Start/Stop recording** (needs `Recording`) | `ContactCenterInterveneInCalls` |
| **Set available**, **Set not ready**, **Set break**, **Sign out of queues** | `ContactCenterInterveneInCalls` |
| **Free agent** (stale Busy or Reserved) | `ContactCenterInterveneInCalls`; never ends a call the provider confirms alive |
| **Open activity** (agent reserved, busy or wrapping up) | **Complete activity** for other users' activities. Opens the activity of their live call, or else the newest work routing or the dialer gave them, on its Complete screen and returns to the dashboard; completing it ends the agent's work |

Provider actions run first and the audited event is published only after the provider confirms. Audit events: `SupervisorTookOver`, `SupervisorEndedCall`, `SupervisorTransferredCall`, `SupervisorChangedRecording`, `SupervisorSetAgentState`, `SupervisorMessagedAgent`, `SupervisorMonitorModeChanged`, `SupervisorFreedAgent`. The supervisor hears the call on their own soft phone, which auto-answers the announced leg. Stale-work detection is `IStaleAgentWorkService` (registered by Supervision).

### Live AI calls

The panel shows only while `CrestApps.OrchardCore.AI` is on; Supervision works without it. The **Live AI calls** panel lists every phone call an AI voice agent is on (customer, AI profile, direction, duration) from `GET Admin/contact-center/dashboard/ai-calls`. **Follow** streams the transcript (`.../ai-calls/{activityId}/transcript`) and **Listen** rings the supervisor's soft phone with a listen-only leg (`.../listen`), both with `MonitorContactCenter`. **Message the AI** (`.../note`), **Take over** (`.../take-over`, the supervisor needs an agent profile) and **End call** (`.../end`) need `ContactCenterInterveneInCalls`. They run through `IAIVoiceCallSupervision` from Automated Voice (see `orchardcore-omnichannel-voice`). A live session runs on the node that answered it; on several nodes enable `OrchardCore.Redis` so commands are relayed to that node. The same actions are offered to API clients at `api/ai/v1/live-calls` (AI API keys).

## Extending the UI

Every screen uses display management. Queue, skill, entry point and dialer profile editors are `IDisplayManager<T>` shapes with display drivers; list pages use Orchard Core `AdminList` (place row shapes for both `SummaryAdmin` and `SummaryAdminGrid`, see `orchardcore-admin-lists`). The soft phone is extended with `DisplayDriver<SoftPhoneWidget>`. The incoming-call modal is extended with `IIncomingCallContextProvider` (Contact Center adds matched customers and accept/decline wiring). Editors that use multi-selects load Orchard Core's `bootstrap-select` resource.

```csharp
using CrestApps.Core;
using CrestApps.OrchardCore.ContactCenter.Core.Models;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.DisplayManagement.Views;

public sealed class QueueCostCenterSettings
{
    public string CostCenter { get; set; }
}

public sealed class QueueCostCenterDisplayDriver : DisplayDriver<ActivityQueue>
{
    public override IDisplayResult Edit(ActivityQueue queue, BuildEditorContext context)
    {
        return Initialize<QueueCostCenterViewModel>("QueueCostCenter_Edit", model =>
        {
            if (queue.TryGet<QueueCostCenterSettings>(out var settings))
            {
                model.CostCenter = settings.CostCenter;
            }
        }).Location("Content:10");
    }

    public override async Task<IDisplayResult> UpdateAsync(ActivityQueue queue, UpdateEditorContext context)
    {
        var model = new QueueCostCenterViewModel();
        await context.Updater.TryUpdateModelAsync(model, Prefix);

        queue.Put(new QueueCostCenterSettings
        {
            CostCenter = model.CostCenter?.Trim(),
        });

        return Edit(queue, context);
    }
}

public class QueueCostCenterViewModel
{
    public string CostCenter { get; set; }
}
```

Register with `services.AddDisplayDriver<ActivityQueue, QueueCostCenterDisplayDriver>();` under `[RequireFeatures("CrestApps.OrchardCore.ContactCenter.Queues")]`. `Put`/`TryGet` (from `CrestApps.Core`) store the settings in the catalog entry's properties, the same pattern the shipped `OutboundLineEndpointDisplayDriver` uses, so the data travels with the queue's recipe step.
