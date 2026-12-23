# AI Record Kinds

The record kinds CrestApps.OrchardCore modules register with `services.AddAIRecordKind<T>(...)`, for the generic record tools `listRecords`, `getRecord`, `saveRecord` and `deleteRecord`. Pass the name as `kind`. A kind is available while **Orchard Core AI Agent** and the feature in its row are on; registration is covered in [SKILL.md](../SKILL.md#record-kinds-instead-of-new-tools).

Kinds in *italics* are read-only: `saveRecord` and `deleteRecord` refuse them, and the result names the dedicated tool, or the admin page, that changes them.

| Feature | Kinds | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.Taxation` | `taxCategory`, `taxType`, `taxJurisdiction`, *`taxRule`*, *`taxTable`* | **Manage taxation**; a category's or jurisdiction's name is set only on create |
| `CrestApps.OrchardCore.Products` | `currency` | **Manage currencies**; a currency products are priced in is not deleted |
| `CrestApps.OrchardCore.Markets` | *`market`* | **Manage markets** |
| `CrestApps.OrchardCore.Shipping` | *`shippingZone`* | **Manage shipping zones, methods and settings** |
| `CrestApps.OrchardCore.PointOfSale` | *`posRegister`*, *`posDepartment`* | **Manage registers and shifts** |
| `CrestApps.OrchardCore.Marketplace` | *`vendor`* | **Manage the marketplace** |
| `CrestApps.OrchardCore.Marketing` | *`marketingSegment`*, *`marketingCampaign`* | **Manage marketing** |
| `CrestApps.OrchardCore.AgenticCommerce` | `agentPlatform` | **Manage AI agent platforms**; keys are issued on the admin page only |
| `CrestApps.OrchardCore.TimeTracker` | *`timeStage`*, *`timeCategory`* | **Manage time stages and categories** |
| `CrestApps.OrchardCore.Assets` | *`assetType`* | **Manage assets** |
| `CrestApps.OrchardCore.Workforce` | *`activityCode`* | **Manage activity codes** |
| `CrestApps.OrchardCore.Workforce.LaborRules` | *`laborRuleSet`* | **Manage labor rules** |
| `CrestApps.OrchardCore.Workforce.ShiftPlanning` | *`shiftTemplate`*, *`rotation`*, *`coverageRequirement`* | **Manage shift templates**, **Plan team schedules** |
| `CrestApps.OrchardCore.Workforce.TimeOff` | *`timeOffType`*, *`timeOffPolicy`*, *`timeOffAllotment`*, *`blackoutPeriod`* | **Manage time-off policies**; `assignTimeOffPolicy` assigns a policy to one worker |
| `CrestApps.OrchardCore.Workforce.TimeClock` | *`timeClockPolicy`* | **Manage time clock policies** |
| `CrestApps.OrchardCore.Workforce.Forecasting` | *`planningGroup`*, *`forecastEvent`*, *`capacityPlan`* | **Manage forecasts** |
| `CrestApps.OrchardCore.Workforce.Adherence` | *`adherenceRuleSet`* | **Manage adherence rules and exceptions** |
| `CrestApps.OrchardCore.ContactCenter.Agents` | `agentStateReasonCode` | **Manage Contact Center agents** |
| `CrestApps.OrchardCore.ContactCenter.Queues` | `contactCenterQueueGroup`, *`contactCenterQueue`* | Queues are written with `saveContactCenterQueue` and deleted with `deleteContactCenterRecord` |
| `CrestApps.OrchardCore.ContactCenter.EntryPoints` | *`contactCenterEntryPoint`* | Written with `saveContactCenterEntryPoint` |
| `CrestApps.OrchardCore.ContactCenter.BusinessHours` | *`businessHoursCalendar`* | Written with `saveBusinessHoursCalendar` |
| `CrestApps.OrchardCore.ContactCenter.Dialer` | `dialerProfile` | **Manage the Contact Center dialer**; a save that relaxes a compliance rule is refused |
| `CrestApps.OrchardCore.Omnichannel.Managements` | `omnichannelCampaign`, `omnichannelCampaignGroup`, `omnichannelDisposition`, *`omnichannelCadence`* | Cadences are written with `saveOmnichannelCadence` and deleted with `deleteOmnichannelRecord`; campaigns are never deleted |
| `CrestApps.OrchardCore.Omnichannel.ChannelEndpoints` | *`omnichannelAddress`* | Written with `saveOmnichannelAddress` |
| `CrestApps.OrchardCore.Omnichannel.Crm` | `leadStatus`, `opportunityStage` | **Manage lead statuses**, **Manage opportunity stages** |
| `CrestApps.OrchardCore.Omnichannel.Messaging` | `messageTemplate` | **Manage the messaging workspace** |
| `CrestApps.OrchardCore.Telephony` | `telephonyExtension` | **Manage telephony extensions** |
| `CrestApps.OrchardCore.Teams` | `team` | **Manage teams**; a team with sub-teams or that another module uses is not deleted |
| `CrestApps.OrchardCore.Scheduling` | `schedulingResource` | **Manage scheduling** |
| `CrestApps.OrchardCore.AI.Quality` | `aiAlertRule`, `aiQACohort`, `aiTestCase` | **Manage AI tests, QA cohorts and alert rules**; an alert rule save adds no notified address |
| `CrestApps.OrchardCore.Approvals` | *`approvalPolicy`* | **Manage approval policies** |
| `CrestApps.OrchardCore.Invoicing.Collections` | `lateFeePolicy` | **Manage invoicing settings**; a save that makes a policy charge more, sooner or more often is refused |
| `CrestApps.OrchardCore.Invoicing.Estimates` | *`estimate`* | **View invoices** to read; drafted with `draftEstimate` |
| `CrestApps.OrchardCore.Invoicing.Recurring` | *`recurringInvoicePlan`* | **View invoices** to read; paused with `pauseOrResumeRecurringPlan` |
| `CrestApps.OrchardCore.Invoicing.Billing` | `usageMeter`, `billableItem` | **Create invoices and change drafts** |
| `CrestApps.OrchardCore.Tickets` | `ticketDesk`, `ticketStatus`, `ticketPriority`, `ticketView` | **Manage ticket settings**; a desk's AI settings are never changed from the chat |
| `CrestApps.OrchardCore.ServiceLevels` | *`serviceLevelPolicy`* | **Manage service level policies** |
| `CrestApps.OrchardCore.BusinessDocuments` | `businessDocumentTemplate` | **Manage business document templates** |
| `CrestApps.OrchardCore.Agreements` | *`agreement`* | **View agreements with accounts and their hours** to read; `saveServiceAgreement` changes field-service terms |
| `CrestApps.OrchardCore.Transactions.PaymentTerms` | `paymentTerm` | **Manage payment terms** |
| `CrestApps.OrchardCore.Transactions` | *`partyCollectionSettings`* | **Manage transactions**; changed with `setPartyCollectionSettings` |

The `kind` argument's schema lists only the kinds of the enabled features, and an unknown kind returns the kinds the caller can use.
