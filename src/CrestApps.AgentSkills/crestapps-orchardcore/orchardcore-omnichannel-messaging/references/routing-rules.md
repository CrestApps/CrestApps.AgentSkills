# Messaging Routing Rules

A conversation nobody owns (the reply to a text a workflow's **Send Text
Message** task or a broadcast sent without an agent, or a thread waiting in a
queue's shared pool) waits until someone claims it. Routing rules assign such
conversations to an agent automatically. They are part of the Omnichannel
Messaging Workspace feature (no separate feature; it enables Teams, which picks
the agent) and work on every messaging channel, email included.

- Admin: **Messaging > Routing Rules** (`MessagingRoutingRulesAdminMenu`),
  permission `ManageMessagingRoutingRules` (`MessagingPermissions.ManageRoutingRules`,
  description "Manage messaging routing rules"), granted to Administrator and
  Supervisor. Buttons: **Add routing rule**, then **Save**.
- Model: `MessagingRoutingRule` (`CrestApps.OrchardCore.Omnichannel.Messaging.Core.Models`),
  a catalog item indexed by `MessagingRoutingRuleIndex`.
- Evaluation: `RoutingRulesRouter` and `IMessagingRoutingRuleEvaluator`; the
  **Messaging Routing Rules** background task sweeps waiting conversations
  every minute (`MessagingRoutingRulesSweep`).

Enabled rules are tried from the lowest **Order** up. The first rule that
applies and finds an agent assigns the conversation; a rule that applies but
finds nobody passes it on, and a conversation no rule assigns stays where it
is. A conversation that already has an agent, or is a person's own, is never
touched.

## When a Rule Applies (`Triggers`, flags)

| Value | Editor label | Default |
|---|---|---|
| `ContactReplied` | **A contact replies to a conversation nobody owns** | On |
| `NewConversation` | **A contact starts a new conversation** (only when the entry point sends it to a queue or to nobody) | On |
| `StartedWithoutAgent` | **A workflow or broadcast starts a conversation without an agent** (assigned as soon as the message is sent) | Off |
| `Waiting` | **A contact's message is still waiting for a person**, after **Wait (minutes)** (`WaitingMinutes`, 5) | On |

Conditions narrow a rule; an empty list takes every value: `Channels`
(case-insensitive channel names such as `SMS` or `Email`), `ServiceAddresses`
(**Business numbers and addresses**), `QueueIds` (the conversation's queue, or
for a new one its entry point's queue) and `CampaignIds`. The campaign is the
conversation's `CampaignId`: the AI hand-off's campaign, or the one a send
recorded (`MessagingDirectSendRequest.CampaignId`, such as the **Send Text
Message** task's **Campaign**, which defaults to the campaign of the
disposition event that started the workflow). A conversation with none takes
the campaign of the contact's latest campaign activity on any channel (the
one worked last, or else the one created last), which is then kept on the
conversation, so a dialer follow-up text and its reply route by campaign.
Each list field has **Select All** and **Deselect All**; empty it again to
take every campaign and none.

## Who Gets It (`CandidateSource`)

| Value | Agents |
|---|---|
| `QueueSignedIn` (default) | Signed in to the queue now (any presence but offline) |
| `QueueMembers` | Every agent entitled to the queue's work |
| `Teams` (`TeamIds`) | Members of the teams and their sub-teams, today |
| `Roles` (`RoleNames`) | Users in the roles |
| `Users` (`UserIds`) | The users picked |

For the queue sources, an empty `CandidateQueueId` means the conversation's own
queue (with its required skills); for a conversation that belongs to no queue
(a workflow or dialer text), it reads the agents of any queue. Only users with
a Contact Center agent profile qualify. `OnlyAvailableAgents` (**Only agents
available for messaging**, on) requires the inbox **Available** switch on and
an open, recently checked-in inbox; `RespectMaxConcurrent` (**Skip agents at
their conversation limit**, on) counts each live call as `VoiceCapacityWeight`
(3) conversations.

## How One Is Picked (`Strategy`)

`RoundRobin` (default; turn kept in the tenant's distributed cache, shared when
the cache is Redis), `LeastOpenConversations` or `LeastLoaded` (open
conversations plus live calls), through the Teams assignment service.

The thread records *Assigned to (agent) by the routing rule (name)*. A queue's
conversation stays the queue's (Routed Distribution can still re-pool it); a
queue-less one becomes the agent's own.

## Recipe and Deployment

The **Messaging Routing Rules** deployment step exports every rule; the
`MessagingRoutingRules` recipe step imports them, matched by `ItemId`.

```json
{
  "steps": [
    {
      "name": "MessagingRoutingRules",
      "Rules": [
        {
          "ItemId": "4rr00000000000000000000001",
          "DisplayText": "Lead replies to the sales team",
          "Enabled": true,
          "Order": 10,
          "Triggers": "ContactReplied, Waiting",
          "WaitingMinutes": 5,
          "Channels": [ "SMS", "Email" ],
          "CandidateSource": "QueueSignedIn",
          "CandidateQueueId": "sales-queue-id",
          "Strategy": "RoundRobin",
          "OnlyAvailableAgents": true,
          "RespectMaxConcurrent": true
        }
      ]
    }
  ]
}
```

## Troubleshooting

| Symptom | Check |
|---|---|
| Rule never assigns | The trigger is off (workflow sends need `StartedWithoutAgent`), the conversation already has an owner, or no candidate is **Available** with the inbox open. |
| Workflow texts stay unassigned | Rule with an empty **Queue** now reads any queue's agents; name a queue to limit it. |
| Same agent every time | `LeastOpenConversations` with idle colleagues offline, or the distributed cache was cleared (round robin restarts). |
| Messaging menu icon missing | A second navigation provider adding under **Messaging** must repeat `.AddClass("messaging").Id("messaging")`; Orchard keeps the first merged item's id. |
