# AI tools and agents

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

The **Work orders agent** (`work-orders-agent`) carries the work order tools with those of Assets, Service Levels and Dispatch's `workOrderCreate`, `workOrderStatus` and `workOrderSummarize`. The **Field service setup agent** (`field-service-setup-agent`) carries the settings, agreement and territory tools.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `answerWorkOrderChecklist` | Saves answers to one of a work order's checklists; answers that do not fit their question are reported, the others saved. | Write | `ManageWorkOrders` |
| `closeWorkOrder` | Cancels an open work order (with a reason) or closes a completed one; both are final. | Destructive | `ManageWorkOrders` |
| `completeWorkOrder` | Completes a work order in progress once its required answers, signature and photos are in, and bills it when the type is billable and a billing feature is on; otherwise returns what is missing. | Destructive | `ManageWorkOrders` |
| `deleteServiceAgreement` | Deletes a draft agreement; any other is canceled instead. | Destructive | `ManageAgreements` |
| `deleteWorkOrderSetting` | Deletes a type no work order uses, a checklist no type uses, a service level nothing uses and no timer counts on (as the Service Levels page does), or a sub-status. | Destructive | the permission of that setting |
| `getServiceAgreement` | Gets one agreement's field service terms and visits. | Read | `ViewAgreements` |
| `getWorkOrderSetting` | Gets one type, checklist, service level or sub-status in full with the JSON schema of its kind's fields; without an ID, the fields a new one starts with. | Read | the permission of that setting |
| `listWorkOrderSettings` | Lists the work order types, checklists, service levels or sub-statuses, with a name search. | Read | the permission of that setting |
| `listWorkOrders` | Lists work orders, newest first, filtered by status (or every open one), type, priority, asset and a search on number or summary, with paging. | Read | `ViewWorkOrders` |
| `recordWorkOrderPartUsed` | Records what was used on a line, taken off a stock location when Inventory is on. | Write | `ManageWorkOrders` |
| `runServiceAgreement` | Makes the work orders of an active agreement that are due now, once each, as the hourly task does; it can also expire the agreement or raise its expiring event. | Write, asks | `ManageAgreements` |
| `saveServiceAgreement` | Creates or updates an agreement with the editor's rules; only the fields given change. | Write, asks | `ManageAgreements` |
| `saveWorkOrderSetting` | Creates or updates a type, checklist, service level or sub-status with its editor's rules; only the fields given change, and the records a type names must exist. | Write | the permission of that setting |
| `setWorkOrderStatus` | Moves an open work order to Ready, Scheduled, In progress or On hold, with an optional sub-status (by name or ID) and note, along the status rules. | Write | `ManageWorkOrders` |
| `updateWorkOrder` | Changes a work order's summary, description, priority, customer, contact, service address, access notes, assets, time window, estimated length and lines with the editor's rules, and adds a note to its history. | Write | `ManageWorkOrders` |

The agreement tools need the Service Agreements feature. Service level settings need `ManageServiceLevelPolicies`; types, checklists and sub-statuses need `ManageWorkOrderSettings`.
