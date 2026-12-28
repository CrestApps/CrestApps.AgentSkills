# AI Tool Catalog

Every tool below registers only while Orchard Core AI Agent (`CrestApps.OrchardCore.AI.Agent`) and the features named with it are on. A tool marked `*` asks for approval: it deletes, sends or pays, changes access, publishes something visitors see at once, or was registered with `.RequireApproval()`. Each tool declares who may call it, usually the permission of the matching admin page.

| Area | Feature (with AI Agent) | Tools |
|---|---|---|
| System | None | `listTimeZones`, `listAIProfiles`, `viewAIProfile`, `listAIConversations`, `viewAIConversation`, `getAIContactMemory` |
| AI quality | `CrestApps.OrchardCore.AI.Quality` | `summarizeAIQuality`, `listAITestCases`, `runAITests`, `listAIAlerts` |
| Recipe | `OrchardCore.Recipes.Core` | `applySiteSettings`*, `getOrchardCoreRecipeJsonSchema`, `listOrchardCoreRecipeStepsAndSchemas`, `importOrchardCoreRecipe`*, `listNonStartupRecipes`, `executeNonStartupRecipe`* |
| Tenant | `OrchardCore.Tenants` | `listStartupRecipes`, `createTenant`*, `getTenant`, `listTenant`, `enableTenant`*, `disableTenant`*, `removeTenant`*, `reloadTenant`, `setupTenant`* |
| Content | `OrchardCore.Contents` | `searchForContentItems`, `getSampleContentItemForContentType`, `getContentItemSchema`, `publishContentItem`*, `unpublishContentItem`*, `getContentItemById`, `deleteContentItem`*, `cloneContentItem`, `createOrUpdateContentItem`*, `getLinkForContentItem` |
| Content item list, version and owner | `OrchardCore.Contents` | `getContentItem`, `listContentItems`, `listContentItemVersions`, `compareContentItemVersions`, `restoreContentItemVersion`, `discardContentItemDraft`*, `changeContentItemOwner`* |
| Content definition | `OrchardCore.ContentTypes` | `getContentTypeDefinition`, `getContentPartDefinition`, `listContentTypesDefinitions`, `listContentPartsDefinitions`, `listContentFieldDefinitions` |
| Shape alternates | `OrchardCore.ContentTypes` | `listShapeAlternates` |
| Content definition recipe | `OrchardCore.ContentTypes`, `OrchardCore.Recipes.Core` | `removeContentTypeDefinition`*, `removeContentPartDefinition`*, `applyContentTypeDefinitionFromRecipe`* |
| Content type part and field | `OrchardCore.ContentTypes` | `saveContentTypePart`*, `removeContentTypePart`*, `saveContentPartField`*, `removeContentPartField`* |
| Content localization | `OrchardCore.ContentLocalization` | `localizeContentItem` |
| Nested content item | `OrchardCore.Flows` | `saveNestedContentItem`*, `removeNestedContentItem`* |
| Content scheduling | `OrchardCore.PublishLater`, `OrchardCore.ArchiveLater` | `scheduleContentItem`* |
| Address and home page | `OrchardCore.Autoroute` | `setHomepage`* |
| Menu | `OrchardCore.Menu` | `getMenuTree`, `saveMenuItem`*, `deleteMenuItem`* |
| Taxonomy | `OrchardCore.Taxonomies` | `getTaxonomyTerms`, `saveTaxonomyTerm`*, `deleteTaxonomyTerm`* |
| Robots.txt | `OrchardCore.Seo` | `getRobotsTxt` |
| Sitemap | `OrchardCore.Sitemaps` | `listSitemaps`, `saveSitemap`, `deleteSitemap`* |
| Media library | `OrchardCore.Media` | `listMediaFiles`, `getMediaFile`, `importMediaFromUrl`*, `moveMediaFiles`, `deleteMedia`* |
| Shortcode | `OrchardCore.Shortcodes` | `listShortcodes` |
| Search index | `OrchardCore.Indexing` | `listIndexProfiles`, `getIndexProfile`, `saveIndexProfile`, `synchronizeIndexProfile`, `rebuildIndexProfile`*, `deleteIndexProfile`* |
| Site search | `OrchardCore.Search` | `searchIndex` |
| Query | `OrchardCore.Queries` | `listQueries`, `runQuery` |
| Feature management | `OrchardCore.Features` | `disableSiteFeature`*, `enableSiteFeature`*, `searchSiteFeature`, `listSiteFeature`, `getSiteFeature` |
| Communication | `OrchardCore.Email`, `OrchardCore.Sms`, `OrchardCore.Notifications` | `sendNotification`*, `sendEmail`*, `sendSmsMessage`* |
| User and role | `OrchardCore.Users`, `OrchardCore.Roles` | `getUserInfo`, `searchForUsers`, `getRoleInfo` |
| User account | `OrchardCore.Users` | `listUsers`, `getUser`, `saveUser`*, `setUserAccountState`*, `deleteUser`* |
| User role | `OrchardCore.Users`, `OrchardCore.Roles` | `setUserRoles`* |
| User access explanation | `OrchardCore.Users`, `OrchardCore.Roles` | `explainUserAccess` |
| User sign-in factor | `OrchardCore.Users.2FA` | `resetUserSignInFactors`* |
| Role and permission | `OrchardCore.Roles` | `listRoles`, `getRole`, `listPermissions`, `saveRole`*, `deleteRole`* |
| OpenID Connect | `OrchardCore.OpenId.Management` | `listOpenIdApplications`, `getOpenIdApplication`, `listOpenIdScopes` |
| Rate limit | `OrchardCore.RateLimits` | `listRateLimitPolicies`, `setRateLimitPolicyEnabled`* |
| Secret | `OrchardCore.Secrets` | `listSecrets` |
| Audit trail | `OrchardCore.AuditTrail` | `listAuditTrailEvents`, `getAuditTrailEvent` |
| Notification | `OrchardCore.Notifications` | `listNotifications`, `markNotifications` |
| Test email and test SMS | `OrchardCore.Email`, `OrchardCore.Sms` | `sendTestEmail`*, `sendTestSms`* |
| Site settings | `OrchardCore.Settings` | `listSiteSettingsGroups`, `getSiteSettings`, `updateSiteSettings`* |
| Generic record | None | `listRecords`, `getRecord`, `saveRecord`, `deleteRecord`* |
| Admin page search | `OrchardCore.Admin` | `findAdminPage` |
| Admin menu | `OrchardCore.AdminMenu`, `OrchardCore.Deployment` | `listAdminMenus`, `saveAdminMenu`* |
| Tenant feature profile | `OrchardCore.Tenants.FeatureProfiles` | `listTenantFeatureProfiles`, `saveTenantFeatureProfile`* |
| Deployment plan | `OrchardCore.Deployment` | `listDeploymentPlans`, `saveDeploymentPlan`*, `deleteDeploymentPlan`* |
| Job | `OrchardCore.Jobs` | `listJobs`, `runJob`* |
| Background task | `OrchardCore.BackgroundTasks` | `listBackgroundTasks`, `runBackgroundTask`* |
| URL rewriting | `OrchardCore.UrlRewriting` | `listUrlRewriteRules`, `saveUrlRewriteRule`*, `deleteUrlRewriteRule`* |
| Dynamic translation | `OrchardCore.DataLocalization` | `listDynamicTranslations`, `saveDynamicTranslations` |
| Workflow | `OrchardCore.Workflows`, `OrchardCore.Recipes.Core` | `getWorkflowType`, `listWorkflowTypes`, `createOrUpdateWorkflow`*, `listWorkflowActivities` |
| Workflow design | `OrchardCore.Workflows` | `getWorkflowActivity`, `editWorkflowDraft`, `listWorkflowTypeVersions`, `cloneWorkflowType`, `setWorkflowTypeEnabled`*, `deleteWorkflowType`* |
| Workflow instance | `OrchardCore.Workflows` | `listWorkflowInstances`, `getWorkflowInstance`, `runWorkflowType`*, `rerunWorkflowInstances`*, `cancelWorkflowInstances`*, `deleteWorkflowInstances`* |
| Workflow signal | `OrchardCore.Workflows.Http` | `triggerWorkflowSignal`* |
| Workflow user task | `OrchardCore.Workflows`, `OrchardCore.Contents`, `OrchardCore.Roles` | `completeWorkflowUserTask`* |
| Data pipeline | `OrchardCore.DataPipelines` | `listDataPipelineStepTypes` |
| Shared link | `OrchardCore.DataPipelines.Core` | `listSharedLinks`, `revokeSharedLink`*, `deleteSharedLink`* |
| AI profile | None | `listAITools`, `saveAIProfile`*, `setAIProfileCapabilities`*, `deleteAIProfile`*, `diagnoseAIProfile`, `listAIProfileVersions`, `restoreAIProfileVersion`*, `testAIProfile`* |
| AI profile template | None | `listAIProfileTemplates`, `saveAIProfileTemplate`*, `deleteAIProfileTemplate`* |
| AI persona | `CrestApps.OrchardCore.AI.Personas` | `listAIPersonas`, `saveAIPersona`*, `deleteAIPersona`* |
| AI tool instance | `CrestApps.OrchardCore.AI.ToolInstances` | `listAIToolInstances`, `saveAIToolInstance`*, `deleteAIToolInstance`* |
| AI provider connection | `CrestApps.OrchardCore.AI.ConnectionManagement` | `listAIProviderConnections` |
| AI deployment and voice | None | `listAIDeployments`, `saveAIDeployment`*, `setAIDeploymentPricing`, `deleteAIDeployment`*, `listAIVoices`, `deleteAIVoice`* |
| AI quality management | `CrestApps.OrchardCore.AI.Quality` | `listAITestRuns`, `createAITestCaseFromConversation` |
| AI API key | `CrestApps.OrchardCore.AI.Chat.Api` | `listAIApiKeys`, `saveAIApiKey`*, `deleteAIApiKey`* |
| AI conversation | `CrestApps.OrchardCore.AI.Chat` | `deleteAIConversation`* |
| MCP connection | `CrestApps.OrchardCore.AI.Mcp` | `listMcpConnections`, `saveMcpConnection`*, `deleteMcpConnection`* |
| MCP server prompt and resource | `CrestApps.OrchardCore.AI.Mcp.Server` | `listMcpPrompts`, `saveMcpPrompt`*, `deleteMcpPrompt`*, `listMcpResources`, `saveMcpResource`*, `deleteMcpResource`* |
| A2A connection | `CrestApps.OrchardCore.AI.A2A` | `listA2AConnections`, `saveA2AConnection`*, `deleteA2AConnection`* |
| AI memory | `CrestApps.OrchardCore.AI.Memory` | `clearAIUserMemory`* |
| AI data source | `CrestApps.OrchardCore.AI.DataSources` | `listAIDataSources`, `saveAIDataSource`*, `deleteAIDataSource`*, `syncAIDataSource`*, `searchAIDataSource` |
| AI profile document | `CrestApps.OrchardCore.AI.Documents.Profiles` | `listAIProfileDocuments` |
| AI file source | `CrestApps.OrchardCore.AI.FileSources` | `listAIFileSources`, `saveAIFileSource`*, `deleteAIFileSource`*, `runAIFileSource`* |
| AI web crawler | `CrestApps.OrchardCore.AI.WebCrawlers` | `listAIWebCrawlers`, `saveAIWebCrawler`*, `deleteAIWebCrawler`*, `runAIWebCrawler`* |
| Data connector | `CrestApps.OrchardCore.DataConnectors` | `listDataConnections`, `saveDataConnection`*, `testDataConnection`*, `deleteDataConnection`*, `listDataConnectionResources`, `listConnectedDataSets`, `getConnectedDataSet`, `saveConnectedDataSet`, `refreshConnectedDataSet`*, `previewConnectedDataSet`, `deleteConnectedDataSet`* |
| Content transfer | `CrestApps.OrchardCore.ContentTransfer` | `listContentTransferTypes`, `listContentTransferEntries`, `getContentTransferEntry`, `setContentImportState`, `deleteContentTransferEntry`* |
| Report | `CrestApps.OrchardCore.Reports` | `listReports`, `getReport`, `runReport`, `exportReport` |
| Report Builder | `CrestApps.OrchardCore.Reports.Builder` | `listReportDataSets`, `getReportDataSetSchema`, `queryReportData`, `saveReportDesign`, `shareReportDesign`*, `restoreReportDesignVersion`, `deleteReportDesign`*, `setReportShareLink`*, `listReportViews`, `saveReportView`, `deleteReportView`*, `listReportGroups`, `saveReportGroup`, `deleteReportGroup`* |
| Report subscription | `CrestApps.OrchardCore.Reports.Subscriptions` | `listReportSubscriptions`, `saveReportSubscription`*, `sendReportSubscription`*, `deleteReportSubscription`* |
| Webhook | `CrestApps.OrchardCore.Webhooks` | `listWebhooks`, `listWebhookEvents`, `saveWebhook`*, `rotateWebhookSecret`*, `deleteWebhook`*, `listWebhookDeliveries`, `sendWebhookDelivery`* |
| Analytics | `CrestApps.OrchardCore.AI.Chat.Analytics` | `queryChatSessionMetrics` |
| NLWeb | `CrestApps.OrchardCore.NLWeb` | `ask` |
| Search Engine Optimization | `CrestApps.OrchardCore.Seo` | `getSchemaOrgOptions`, `configureContentTypeSchemaOrg`*, `configureSiteStructuredData` |
| Calendar | `CrestApps.OrchardCore.Calendars` | `listCalendars`, `findCalendarEvents`, `findFreeTime`, `createCalendarEvent`*, `moveCalendarEvent`*, `cancelCalendarEvent`* |
| Learning | `CrestApps.OrchardCore.Learning.AI`, `CrestApps.OrchardCore.Learning.Assessments` | `getMyLearningProgress`, `getMyNextLesson`, `explainMyQuizResult`, `listOverdueLearners`, `listLearnersExpiringSoon` |
| Survey | `CrestApps.OrchardCore.Surveys.AI` | `list_surveys`, `get_survey_results`, `create_survey_draft` |
| Scheduling | `CrestApps.OrchardCore.Scheduling` | `listAppointmentTypes`, `findAppointmentSlots`, `bookAppointment`, `changeAppointment` |
| Ticket | `CrestApps.OrchardCore.Tickets` | `listTicketOptions`, `searchTickets`, `getTicket`, `createTicket`, `addTicketReply`*, `updateTicket` |
| Service level | `CrestApps.OrchardCore.ServiceLevels` | `listServiceLevelRisks`, `getServiceLevelTimers` |
| Knowledge Base | `CrestApps.OrchardCore.KnowledgeBase` | `searchKnowledgeBase`, `getKnowledgeArticle` |
| Timeline | `CrestApps.OrchardCore.Timeline` | `getTimeline`, `addTimelineNote` |
| Approval | `CrestApps.OrchardCore.Approvals` | `listApprovalRequests`, `getApprovalRequest`, `decideApprovalRequest`* |
| Commerce | `CrestApps.OrchardCore.AgenticCommerce`, `CrestApps.OrchardCore.Products.Listing`, `CrestApps.OrchardCore.Products.Feeds` | `searchStoreProducts`, `getStoreProduct`, `startStoreCheckout`, `addToStoreCart`, `getStoreCart` |
| User display name | `CrestApps.OrchardCore.Users.DisplayName` | `setUserDisplayName` |
| User avatar | `CrestApps.OrchardCore.Users.Avatars` | `setUserAvatar` |
| Party search | `CrestApps.OrchardCore.Users` | `findParty` |
| Content access | `CrestApps.OrchardCore.ContentAccessControl` | `getContentItemAccessRoles`, `setContentItemAccessRoles`* |
| Structured data check | `CrestApps.OrchardCore.Seo` | `getContentItemStructuredData` |
| SEO Expert | `CrestApps.OrchardCore.Seo` | `getSiteSeoOverview`, `findSeoPages`, `getPageSeoReport`, `auditSeoPage`, `queueSeoAudits`, `getPageMarkdown`, `updateSeoMetadata`, `updateSearchOptimization`, `proposeContentEdit`, `setContentItemSchemaOrg`, `configureSeoAudits`, `configureLlmsTxt`, `configureAICrawlers`, `configureIndexNow`, `submitToIndexNow`* |
| Child tenant | `CrestApps.OrchardCore.TenantHierarchy.Parent` | `listChildTenants`, `saveChildTenant`*, `changeChildTenantState`*, `removeChildTenant`*, `restoreChildTenant`*, `retryChildTenantSetup`*, `discardChildTenant`*, `listChildTenantFeatures`, `setChildTenantFeatures`*, `listChildTenantAccessGrants`, `grantChildTenantAccess`*, `revokeChildTenantAccess`* |
| Tenant hierarchy platform | `CrestApps.OrchardCore.TenantHierarchy.Platform` | `getTenantHierarchyOverview`, `saveParentTenant`*, `changeParentTenantState`*, `unmakeParentTenant`*, `removeParentTenant`*, `moveChildTenant`*, `detachChildTenant`* |
| Time zone map | `CrestApps.OrchardCore.TimeZones` | `listTimeZoneMaps` |
| Phone number verification | `CrestApps.OrchardCore.PhoneNumbers.Verifications` | `listPhoneNumberVerifications`, `retryPhoneNumberVerifications`* |
| Geo and territory | `CrestApps.OrchardCore.Geo` | `listServiceTerritories`, `saveServiceTerritory`, `deleteServiceTerritory`*, `findServiceTerritory`* |
| Account | `CrestApps.OrchardCore.Accounts`, `CrestApps.OrchardCore.Accounts.Members`, `CrestApps.OrchardCore.Accounts.Locations`, `CrestApps.OrchardCore.Accounts.Team` | `listAccounts`, `getAccount`, `setAccountMembers`*, `saveAccountLocation`, `deleteAccountLocation`*, `setAccountTeam`* |
| Business buying and price list | `CrestApps.OrchardCore.Accounts.B2B` | `getB2BAccountSummary`, `saveB2BAccountSettings`*, `configureB2BPunchout`*, `listPriceLists`, `savePriceList`, `deletePriceList`* |
| Customer | `CrestApps.OrchardCore.Customers`, `CrestApps.OrchardCore.Customers.StoreCredit`, `CrestApps.OrchardCore.Customers.Loyalty` | `listCustomers`, `getCustomer`, `saveCustomer`, `saveCustomerAddress`, `deleteCustomerAddress`*, `exportCustomerData`*, `eraseCustomerData`*, `adjustCustomerStoreCredit`*, `adjustCustomerLoyaltyPoints`* |
| Team | `CrestApps.OrchardCore.Teams` | `listTeamMembers` |
| Skill and certificate | `CrestApps.OrchardCore.Skills` | `listSkills`, `saveSkill`, `deleteSkill`*, `saveCertificationType`, `deleteCertificationType`*, `getSubjectSkills`, `saveSkillAssignment`, `findSkillHolders`, `listCertificates`, `saveCertificate`, `setCertificateStatus`, `deleteCertificate`* |
| Staff | `CrestApps.OrchardCore.Staff` | `getStaffMember`, `saveStaffMember`, `terminateStaffMember`*, `deleteStaffMember`*, `listStaffCapabilities`, `saveStaffCapability`, `deleteStaffCapability`* |
| Store setup | `CrestApps.OrchardCore.Commerce` | `getStoreSetupGuide`, `runStoreSetupStep`* |
| Product and currency | `CrestApps.OrchardCore.Products` | `listProducts`, `updateProductPricing`*, `saveProductVariants`* |
| Product feed | `CrestApps.OrchardCore.Products.Feeds` | `getProductFeedStatus`, `regenerateProductFeedKey`* |
| Inventory | `CrestApps.OrchardCore.Inventory` | `listStockItems`, `getStockItem`, `adjustStock`, `transferStock`, `importStockCounts`, `syncInventory`, `listStockLocations`, `saveStockLocation`, `deleteStockLocation`* |
| Purchase order | `CrestApps.OrchardCore.Inventory.PurchaseOrders` | `listPurchaseOrders`, `getPurchaseOrder`, `savePurchaseOrder`, `markPurchaseOrderOrdered`, `receivePurchaseOrder`, `cancelPurchaseOrder`*, `deletePurchaseOrder`* |
| Coupon | `CrestApps.OrchardCore.Checkout` | `listCoupons`, `getCoupon`, `saveCoupon`*, `deleteCoupon`*, `generateCouponCodes`* |
| Order | `CrestApps.OrchardCore.Orders` | `listOrders`, `getOrder`, `previewRefund`, `refundOrder`*, `cancelOrder`*, `resendOrderConfirmation`*, `saveDraftOrder`, `sendOrderInvoice`* |
| Return | `CrestApps.OrchardCore.Orders.Returns` | `listOrderReturns`, `getOrderReturn`, `updateOrderReturnStatus`*, `receiveOrderReturn` |
| Gift card | `CrestApps.OrchardCore.Orders.GiftCards` | `listGiftCards`, `getGiftCard`, `issueGiftCard`*, `updateGiftCard`, `adjustGiftCardBalance`*, `emailGiftCard`* |
| Order diagnosis | `CrestApps.OrchardCore.Orders` | `diagnoseOrder` |
| Shipping | `CrestApps.OrchardCore.Shipping` | `getOrderFulfillment`, `createShipment`, `shipShipment`*, `updateShipmentStatus`, `deleteShipment`*, `getShipmentLabelRates`, `buyShipmentLabel`*, `testShippingRates` |
| Fulfillment partner | `CrestApps.OrchardCore.Fulfillment` | `listFulfillmentRequests`, `sendOrderToFulfillmentPartners`* |
| Stripe | `CrestApps.OrchardCore.Stripe` | `getStripeConnectionStatus`, `disconnectStripe`* |
| Transaction | `CrestApps.OrchardCore.Transactions` | `listTransactions`, `getTransaction`, `recordTransactionPayment`*, `previewTransactionAction`, `reverseTransactionEntry`*, `applyTransactionCredit`*, `adjustTransaction`*, `cancelTransaction`*, `cancelTransactionAutoCharge`*, `sendTransactionNotice`*, `addTransactionNote`, `setPartyCollectionSettings` |
| Payment, refund and payment issue | `CrestApps.OrchardCore.Transactions`, `CrestApps.OrchardCore.Checkout` | `listPayments`, `refundPayment`*, `listRefunds`, `resolveRefund`*, `listPaymentIssues`, `resolvePaymentIssue` |
| Invoicing | `CrestApps.OrchardCore.Invoicing`, `CrestApps.OrchardCore.Invoicing.Collections` | `findInvoices`, `summarizeReceivables`, `draftInvoice`, `sendInvoiceReminder`*, `getInvoice`, `issueInvoice`*, `decideInvoiceApproval`*, `previewInvoiceAction`, `voidInvoice`*, `writeOffInvoice`*, `recordInvoicePayment`*, `sendInvoiceStatement`* |
| Invoicing credit note, estimate and recurring plan | `CrestApps.OrchardCore.Invoicing`, `CrestApps.OrchardCore.Invoicing.Estimates`, `CrestApps.OrchardCore.Invoicing.Recurring` | `previewCreditNote`, `issueCreditNote`*, `draftEstimate`, `sendEstimate`*, `convertEstimateToInvoice`, `pauseOrResumeRecurringPlan`* |
| Point of sale | `CrestApps.OrchardCore.PointOfSale` | `listRegisterShifts`, `declareShiftTips`* |
| Subscription | `CrestApps.OrchardCore.Subscriptions` | `listSubscriptions`, `getSubscription`, `cancelSubscription`*, `setSubscriptionPaused`* |
| Site provisioning | `CrestApps.OrchardCore.Subscriptions.Tenants` | `listSiteProvisioningJobs`, `resolveSiteProvisioningJob` |
| Installment plan | `CrestApps.OrchardCore.Subscriptions.Installments` | `listInstallmentPlans`, `getInstallmentPlan`, `createInstallmentPlan`, `chargeInstallmentPayment`*, `cancelInstallmentPlan`* |
| Membership | `CrestApps.OrchardCore.Memberships` | `listMemberships`, `endMembership`* |
| Marketplace | `CrestApps.OrchardCore.Marketplace` | `getVendor` |
| Listing moderation | `CrestApps.OrchardCore.Classifieds` | `listClassifieds`, `moderateClassified`* |
| Fundraising | `CrestApps.OrchardCore.Fundraising` | `getFundraisingCampaignProgress` |
| Digital download | `CrestApps.OrchardCore.Downloads` | `listOrderDownloads`, `setOrderDownloadAccess` |
| Product review | `CrestApps.OrchardCore.Reviews` | `listProductReviews`, `moderateProductReview`, `deleteProductReview`* |
| Marketing | `CrestApps.OrchardCore.Marketing` | `getMarketingSegment`, `sendMarketingCampaignTest`*, `sendMarketingCampaign`*, `cancelMarketingCampaign` |
| Booking | `CrestApps.OrchardCore.Bookings` | `listBookings`, `getBooking`, `completeBooking`, `cancelBooking`*, `chargeBookingBalance`*, `listBookingDates`, `saveBookingDate` |
| Agentic commerce admin | `CrestApps.OrchardCore.AgenticCommerce` | `listAgentCheckouts` |
| Agent product feed | `CrestApps.OrchardCore.AgenticCommerce.Feeds` | `getAgentFeedStatus`, `pushAgentFeeds`* |
| Omnichannel activity | `CrestApps.OrchardCore.Omnichannel.Managements` | `listOmnichannelActivities`, `getOmnichannelActivity`, `completeOmnichannelActivity`, `purgeOmnichannelActivities`* |
| Omnichannel activity load | `CrestApps.OrchardCore.Omnichannel.Managements` | `listActivityBatches`, `saveActivityBatch`, `previewActivityBatch`, `loadActivityBatch`*, `deleteActivityBatch`* |
| Omnichannel cadence | `CrestApps.OrchardCore.Omnichannel.Managements` | `saveOmnichannelCadence`, `deleteOmnichannelRecord`* |
| Omnichannel subject flow, not-in-service and AI call | `CrestApps.OrchardCore.Omnichannel.Managements` | `listSubjectFlows`, `saveSubjectAction`, `listNotInServiceNumbers`, `setNumberNotInService`, `startAIActivity`*, `recordContactOptOut`, `checkContactConsent`, `cancelAIActivity` |
| Omnichannel address | `CrestApps.OrchardCore.Omnichannel.ChannelEndpoints` | `saveOmnichannelAddress`* |
| Omnichannel CRM | `CrestApps.OrchardCore.Omnichannel.Crm` | `convertLead` |
| Messaging workspace | `CrestApps.OrchardCore.Omnichannel.Messaging` | `listMessagingConversations`, `getMessagingConversation`, `sendMessagingMessage`*, `updateMessagingConversation`, `transferMessagingConversation`, `setMessagingAvailability`, `listMessagingBroadcasts`, `sendMessagingBroadcast`* |
| Contact Center queue | `CrestApps.OrchardCore.ContactCenter.Queues` | `saveContactCenterQueue`, `deleteContactCenterRecord`* |
| Contact Center entry point | `CrestApps.OrchardCore.ContactCenter.EntryPoints` | `saveContactCenterEntryPoint` |
| Contact Center business hours | `CrestApps.OrchardCore.ContactCenter.BusinessHours` | `saveBusinessHoursCalendar`*, `checkBusinessHours` |
| Contact Center agent | `CrestApps.OrchardCore.ContactCenter.Agents`, `CrestApps.OrchardCore.ContactCenter.AgentEntitlements`, `CrestApps.OrchardCore.ContactCenter.Queues` | `listContactCenterAgents`, `saveContactCenterAgent`* |
| Contact Center callback | `CrestApps.OrchardCore.ContactCenter.Dialer` | `listCallbackRequests` |
| Contact Center voice media | `CrestApps.OrchardCore.ContactCenter` | `listVoiceMedia`, `saveVoiceMedia`, `resyncVoiceMedia`* |
| Contact Center call recording | `CrestApps.OrchardCore.ContactCenter.Recording` | `listCallRecordings`, `getCallRecording`, `shareCallRecording`*, `eraseCallRecording`* |
| Contact Center shared voicemail | `CrestApps.OrchardCore.ContactCenter.InboundVoice` | `listSharedVoicemails`, `updateSharedVoicemail`, `callBackSharedVoicemail`*, `deleteSharedVoicemail`* |
| Contact Center supervision | `CrestApps.OrchardCore.ContactCenter.Supervision` | `listLiveAIVoiceCalls`, `getLiveAIVoiceCallTranscript`, `sendNoteToLiveAIVoiceCall`*, `freeContactCenterAgent`*, `sendMessageToContactCenterAgent` |
| Contact Center agent workspace | `CrestApps.OrchardCore.ContactCenter.Agents` | `getMyAgentWorkState`, `setContactCenterAgentState` |
| Contact Center interval statistics | `CrestApps.OrchardCore.ContactCenter.IntervalStatistics` | `getIntervalStatisticsStatus`, `rebuildIntervalStatistics` |
| Contact Center health | `CrestApps.OrchardCore.ContactCenter`, `OrchardCore.HealthChecks` | `getContactCenterHealth` |
| Telephony soft phone | `CrestApps.OrchardCore.Telephony.SoftPhone.Core` | `dialFromSoftPhone`* |
| Telnyx | `CrestApps.OrchardCore.Telnyx` | `getTelnyxConnectionStatus`, `listTelnyxNumbers`, `searchTelnyxAvailableNumbers`, `setTelnyxNumberCallerName`* |
| Local do-not-call list | `CrestApps.OrchardCore.DncRegistry.Local` | `listLocalDncLists`, `importLocalDncList`*, `setLocalDncListImportState`*, `deleteLocalDncList`* |
| Calendar management | `CrestApps.OrchardCore.Calendars` | `getCalendar`, `saveCalendar`*, `shareCalendar`*, `deleteCalendar`*, `getCalendarEvent`, `updateCalendarEvent`*, `deleteCalendarEvent`*, `respondToCalendarEvent`*, `listCalendarCategories`, `saveCalendarCategory`, `deleteCalendarCategory`* |
| Team availability | `CrestApps.OrchardCore.Calendars.Teams` | `getTeamAvailability` |
| Calendar feed | `CrestApps.OrchardCore.Calendars.Feeds` | `resetCalendarFeedAddress`* |
| Scheduling administration | `CrestApps.OrchardCore.Scheduling` | `listAppointments`, `getAppointment`, `setAppointmentStatus`*, `getAppointmentType`, `saveAppointmentType`, `deleteAppointmentType`*, `listAppointmentWaitlist`, `addToAppointmentWaitlist`, `removeFromAppointmentWaitlist` |
| Work order | `CrestApps.OrchardCore.WorkOrders` | `listWorkOrders`, `updateWorkOrder`, `setWorkOrderStatus`, `closeWorkOrder`*, `recordWorkOrderPartUsed`, `answerWorkOrderChecklist`, `completeWorkOrder`*, `listWorkOrderSettings`, `getWorkOrderSetting`, `saveWorkOrderSetting`, `deleteWorkOrderSetting`* |
| Agreement | `CrestApps.OrchardCore.Agreements` | `getAgreementBalance` |
| Service agreement | `CrestApps.OrchardCore.WorkOrders.Agreements` | `getServiceAgreement`, `saveServiceAgreement`, `runServiceAgreement`, `deleteServiceAgreement`* |
| Dispatch administration | `CrestApps.OrchardCore.Dispatch` | `listVisits`, `getVisit`, `createVisits`, `updateVisit`, `setVisitStatus`*, `closeVisit`*, `getDispatchBoard`, `getFieldServiceKpis` |
| Time Tracker | `CrestApps.OrchardCore.TimeTracker` | `getMyTimeStatus`, `clockMyTime`, `listTimeEntries`, `getTimeTotals`, `saveTimeEntry`, `deleteTimeEntry`* |
| Asset | `CrestApps.OrchardCore.Assets` | `listAssets`, `getAsset`, `recordAssetMeterReading` |
| Workforce time-off administration | `CrestApps.OrchardCore.Workforce.TimeOff` | `listTimeOffRequests`, `decideTimeOffRequest`*, `getWorkerTimeOff`, `adjustTimeOffBalance`*, `assignTimeOffPolicy` |
| Workforce time clock administration | `CrestApps.OrchardCore.Workforce.TimeClock` | `listTimesheets`, `getTimesheet`, `prepareTimesheets`, `decideTimesheet`*, `saveTimesheetPunch`*, `removeTimesheetPunch`*, `addTimesheetLine`*, `removeTimesheetLine`*, `decidePunchCorrection`*, `listAttendanceExceptions`, `decideAttendanceException`, `getWorkerTimeClock` |
| Workforce shift schedule | `CrestApps.OrchardCore.Workforce.ShiftPlanning` | `listShiftSchedules`, `getShiftSchedule`, `createShiftSchedule`, `saveDraftShift`, `deleteDraftShift`, `fillShiftSchedule`, `publishShiftSchedule`*, `changePublishedShift`*, `deleteShiftSchedule`*, `workforceFindCover`, `workforceExplainViolations`, `workforceWhoIsWorking` |
| Workforce labor rule | `CrestApps.OrchardCore.Workforce.LaborRules` | `listLaborRuleOverrides`, `listPredictabilityPay`, `decidePredictabilityPay`* |
| Workforce open shift and shift trade | `CrestApps.OrchardCore.Workforce.ShiftPlanning` | `listOpenShifts`, `postOpenShift`*, `decideOpenShiftClaim`*, `cancelOpenShift`, `listShiftTrades`, `createShiftTrade`*, `decideShiftTrade`* |
| Workforce: my open shifts | `CrestApps.OrchardCore.Workforce.ShiftPlanning`, `CrestApps.OrchardCore.Workforce.Portal` | `listMyOpenShifts`, `claimOpenShift` |
| Workforce adherence | `CrestApps.OrchardCore.Workforce.Adherence` | `getAdherenceDay`, `listAdherenceExceptions`, `addAdherenceException`, `deleteAdherenceException`* |
| Workforce intraday | `CrestApps.OrchardCore.Workforce.Intraday` | `getIntradayStatus`, `reforecastIntraday`, `postIntradayOffer`*, `closeIntradayOffer` |
| Workforce forecasting | `CrestApps.OrchardCore.Workforce.Forecasting` | `listForecasts`, `getForecast`, `getCapacityPlanProjection` |
| Workforce for Contact Center | `CrestApps.OrchardCore.Workforce.ContactCenter`, `CrestApps.OrchardCore.Workforce.ContactCenter.TimeTracker` | `createWorkersForAgents`, `getContactCenterTimeStages`, `saveContactCenterTimeStages` |
| Dispatch helpers | `CrestApps.OrchardCore.Dispatch` | `dispatchFindTechnician`, `dispatchOptimizeAndExplain`, `dispatchRescheduleVisit`, `dispatchWhereIsMyTechnician` |
| Staff lookup | `CrestApps.OrchardCore.Staff` | `staffFind`, `staffReportingLine` |
| Work order helpers | `CrestApps.OrchardCore.WorkOrders` | `workOrderCreate`, `workOrderStatus`, `workOrderSummarize` |
| Workforce self-service | `CrestApps.OrchardCore.Workforce` features | `workforceForecastSummary`, `workforceMySchedule`, `workforceOutOfAdherence`, `workforceRequestTimeOff`, `workforceTimeOffBalance` |
| Payroll | `CrestApps.OrchardCore.Payroll.AI` | `payrollMyPayStatement`, `payrollPayRunChanges` |
| Admin color schemes | The admin theme's schemes | `listAdminSchemes`, `saveAdminScheme`, `setDefaultAdminScheme`* |

Not listed here: the document, tabular, presentation, Word and PDF tools of AI Documents (see `orchardcore-ai-documents`), the user memory tools (see `orchardcore-ai-memory`), the agent discovery tools of A2A (see `orchardcore-ai-a2a-client`), and the call tools `endCall`, `pressKeys`, `collectSecureDigits` and `transferToLiveAgent`, which a live conversation adds by itself.
