# AI Tool Catalog

Every AI tool CrestApps.OrchardCore registers in code, grouped by area. Use it to choose tools for an AI profile, profile template or chat interaction, or to find the feature that makes a tool appear. Agents that bundle these tools are listed in [SKILL.md](../SKILL.md#agents-that-come-with-features).

- A tool is registered only while the **Orchard Core AI Agent** feature (`CrestApps.OrchardCore.AI.Agent`) **and** the feature in its row are on. The in-conversation tools at the end are the only exception.
- **Bold** names ask the user to **Allow** or **Deny** every call (a Destructive, External or Security tool, or one registered with `.RequireApproval()`). Where nobody can click **Allow** (a workflow, a voice call, an SMS conversation, an MCP client), the tool is offered but does not run.
- Tools that change the site check the signed-in caller's own permission, the one the matching admin page checks, and refuse anonymous callers, except the storefront tools marked safe for visitors (`MarkAIToolAnonymousSafe`). The older lookups such as `getContentItemById` and `searchForContentItems`, and `sendEmail`, `sendSmsMessage` and `sendNotification`, check none.
- Names are camelCase except the Surveys tools, which are snake_case. Every name is the one the model calls and the suffix of the `AccessAITool_{toolName}` permission.
- `listRecords`, `getRecord`, `saveRecord` and `deleteRecord` work on every record kind an enabled feature registers; the 66 kinds are listed in [record-kinds.md](../../orchardcore-ai-tools/references/record-kinds.md) of `orchardcore-ai-tools`.

## Orchard Core: content and site structure

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `OrchardCore.Contents` | `searchForContentItems`, `getSampleContentItemForContentType`, `getContentItemSchema`, `publishContentItem`, `unpublishContentItem`, `getContentItemById`, **`deleteContentItem`**, `cloneContentItem`, `createOrUpdateContentItem`, `getLinkForContentItem`, `getContentItem`, `listContentItems`, `listContentItemVersions`, `compareContentItemVersions`, `restoreContentItemVersion`, **`discardContentItemDraft`**, **`changeContentItemOwner`** | `ViewContent`, `EditContent`, `PublishContent`, `DeleteContent` or `CloneContent` on the item; `getContentItemSchema` is a system tool and also needs `CrestApps.OrchardCore.Recipes` |
| `OrchardCore.ContentTypes` | `getContentTypeDefinition`, `getContentPartDefinition`, `listContentTypesDefinitions`, `listContentPartsDefinitions`, `listContentFieldDefinitions`, `listShapeAlternates`, `saveContentTypePart`, **`removeContentTypePart`**, `saveContentPartField`, **`removeContentPartField`** | `EditContentTypes` to change; `ViewContentTypes` for `listShapeAlternates` |
| `OrchardCore.ContentTypes` + `OrchardCore.Recipes.Core` | **`removeContentTypeDefinition`**, **`removeContentPartDefinition`**, **`applyContentTypeDefinitionFromRecipe`** | `EditContentTypes`; `applyContentTypeDefinitionFromRecipe` also **Import Data** |
| `OrchardCore.ContentLocalization` | `localizeContentItem` | `LocalizeContent` on the item and `EditContent` for its type |
| `OrchardCore.Flows` | `saveNestedContentItem`, **`removeNestedContentItem`** | `EditContent` on the parent; saves a draft unless `isDraft` is `false` |
| `OrchardCore.PublishLater` or `OrchardCore.ArchiveLater` | `scheduleContentItem` | `PublishContent` |
| `OrchardCore.Autoroute` | **`setHomepage`** | `SetHomepage` and `PublishContent` |
| `OrchardCore.Menu` | `getMenuTree`, `saveMenuItem`, **`deleteMenuItem`** | **Manage menus**; draft unless `publish: true` |
| `OrchardCore.Taxonomies` | `getTaxonomyTerms`, `saveTaxonomyTerm`, **`deleteTaxonomyTerm`** | **Manage taxonomies**; draft unless `publish: true` |
| `OrchardCore.Seo` | `getRobotsTxt` | **Manage SEO related settings** |
| `OrchardCore.Sitemaps` | `listSitemaps`, `saveSitemap`, **`deleteSitemap`** | **Manage sitemaps** |

## Orchard Core: media, design and search

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `OrchardCore.Media` | `listMediaFiles`, `getMediaFile`, **`importMediaFromUrl`**, `moveMediaFiles`, **`deleteMedia`** | **Manage Media** plus the folder permission; `importMediaFromUrl` refuses internal addresses |
| `OrchardCore.Shortcodes` | `listShortcodes` | Signed-in user |
| `OrchardCore.Indexing` | `listIndexProfiles`, `getIndexProfile`, `saveIndexProfile`, `synchronizeIndexProfile`, **`rebuildIndexProfile`**, **`deleteIndexProfile`** | **Manage Indexes** |
| `OrchardCore.Search` | `searchIndex` | **Query any index** on the index profile |
| `OrchardCore.Queries` | `listQueries`, `runQuery` | **Manage queries** to list; `runQuery` checks **Execute Api - *query name*** (implied by **Execute Api - All queries**) and redacts credential columns |
| `TheAdmin` + `OrchardCore.Deployment` | `listAdminSchemes`, `saveAdminScheme`, **`setDefaultAdminScheme`** | Admin color schemes; `setDefaultAdminScheme` always asks |

## Orchard Core: users, security and messaging

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `OrchardCore.Users` | `listUsers`, `getUser`, **`saveUser`**, **`setUserAccountState`**, **`deleteUser`**, `getUserInfo`, `searchForUsers` | **List all users**, **View user profiles**, **Edit any user**, **Delete any user**; `getUserInfo` and `searchForUsers` are older lookups |
| `OrchardCore.Users` + `OrchardCore.Roles` | **`setUserRoles`**, `explainUserAccess` | **Edit any user**; `explainUserAccess` needs **View Roles** and **View user profiles** |
| `OrchardCore.Users.2FA` | **`resetUserSignInFactors`** | **Disable two-factor authentication for any user** |
| `OrchardCore.Roles` | `listRoles`, `getRole`, `listPermissions`, **`saveRole`**, **`deleteRole`**, `getRoleInfo` | **View Roles**, **Manage Roles** |
| `OrchardCore.OpenId.Management` | `listOpenIdApplications`, `getOpenIdApplication`, `listOpenIdScopes` | Read only |
| `OrchardCore.RateLimits` | `listRateLimitPolicies`, **`setRateLimitPolicyEnabled`** | **Manage Rate Limits** |
| `OrchardCore.Secrets` | `listSecrets` | **View secrets**; values are never returned |
| `OrchardCore.AuditTrail` | `listAuditTrailEvents`, `getAuditTrailEvent` | **View audit trail** |
| `OrchardCore.Notifications` | `sendNotification`, `listNotifications`, `markNotifications` | **Manage notifications**; `sendNotification` checks no permission |
| `OrchardCore.Email` | **`sendEmail`**, **`sendTestEmail`** | `sendTestEmail` needs **Manage Email Settings**; `sendEmail` checks no permission |
| `OrchardCore.Sms` | **`sendSmsMessage`**, **`sendTestSms`** | `sendTestSms` needs **Manage SMS Settings**; `sendSmsMessage` checks no permission |

## Orchard Core: site administration

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `OrchardCore.Settings` (always on) | `listSiteSettingsGroups`, `getSiteSettings`, **`updateSiteSettings`** | Settings page permission per group; refuses login, registration, HTTPS, reverse proxy and AI chat, MCP and WebMCP sections |
| `OrchardCore.Admin` | `findAdminPage` | **Access admin panel** |
| `OrchardCore.AdminMenu` + `OrchardCore.Deployment` | `listAdminMenus`, **`saveAdminMenu`** | **Manage the admin menu** |
| `OrchardCore.Features` | **`disableSiteFeature`**, `enableSiteFeature`, `searchSiteFeature`, `listSiteFeature`, `getSiteFeature` | **Manage Features** to enable or disable |
| `OrchardCore.Tenants` | `listStartupRecipes`, `createTenant`, `getTenant`, `listTenant`, `enableTenant`, **`disableTenant`**, **`removeTenant`**, `reloadTenant`, **`setupTenant`** | **Manage tenants** |
| `OrchardCore.Tenants.FeatureProfiles` (Default tenant) | `listTenantFeatureProfiles`, **`saveTenantFeatureProfile`** | **Manage tenant feature profiles** |
| `OrchardCore.Recipes.Core` | **`applySiteSettings`**, `getOrchardCoreRecipeJsonSchema`, `listOrchardCoreRecipeStepsAndSchemas`, **`importOrchardCoreRecipe`**, `listNonStartupRecipes`, **`executeNonStartupRecipe`** | **Import Data** for `applySiteSettings` and `importOrchardCoreRecipe`; **Manage Recipes** for `executeNonStartupRecipe` |
| `OrchardCore.Deployment` | `listDeploymentPlans`, **`saveDeploymentPlan`**, **`deleteDeploymentPlan`** | **Manage deployment plans** |
| `OrchardCore.BackgroundTasks` | `listBackgroundTasks`, **`runBackgroundTask`** | **Manage background tasks** |
| `OrchardCore.UrlRewriting` | `listUrlRewriteRules`, **`saveUrlRewriteRule`**, **`deleteUrlRewriteRule`** | **Manage URLs rewriting rules** |
| `OrchardCore.DataLocalization` | `listDynamicTranslations`, `saveDynamicTranslations` | **Manage all dynamic translations** to save |

## Orchard Core: automation

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `OrchardCore.Workflows` | `getWorkflowType`, `listWorkflowTypes`, `getWorkflowActivity`, `editWorkflowDraft`, `listWorkflowTypeVersions`, `cloneWorkflowType`, **`setWorkflowTypeEnabled`**, **`deleteWorkflowType`**, `listWorkflowInstances`, `getWorkflowInstance`, **`runWorkflowType`**, **`rerunWorkflowInstances`**, **`cancelWorkflowInstances`**, **`deleteWorkflowInstances`** | **Manage workflows**; running needs **Execute workflows** |
| `OrchardCore.Workflows` + `OrchardCore.Recipes.Core` | **`createOrUpdateWorkflow`**, `listWorkflowActivities` | **Manage workflows** and **Import Data** |
| `OrchardCore.Workflows.Http` | **`triggerWorkflowSignal`** | **Execute workflows** |
| `OrchardCore.Workflows` + `OrchardCore.Contents` + `OrchardCore.Roles` | **`completeWorkflowUserTask`** | `EditContent` on the item |
| `OrchardCore.DataPipelines` | `listDataPipelineStepTypes` | **View data pipelines and their runs** |
| `OrchardCore.DataPipelines.Core` | `listSharedLinks`, **`revokeSharedLink`**, **`deleteSharedLink`** | **Manage shared links** |

## CrestApps AI

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| (AI Agent alone) | `listTimeZones`, `listAIProfiles`, `viewAIProfile`, `listAIConversations`, `viewAIConversation`, `getAIContactMemory` | Older lookups, no caller check |
| `CrestApps.OrchardCore.AI` | `listAITools`, `saveAIProfile`, **`setAIProfileCapabilities`**, **`deleteAIProfile`**, `diagnoseAIProfile`, `listAIProfileVersions`, **`restoreAIProfileVersion`**, **`testAIProfile`**, `listAIProfileTemplates`, `saveAIProfileTemplate`, **`deleteAIProfileTemplate`**, `listAIDeployments`, **`saveAIDeployment`**, `setAIDeploymentPricing`, **`deleteAIDeployment`**, `listAIVoices`, **`deleteAIVoice`** | **Manage AI profiles**, **Manage AI profile templates**, **Manage AI deployments**; `testAIProfile` makes paid model calls |
| `CrestApps.OrchardCore.AI.Personas` | `listAIPersonas`, `saveAIPersona`, **`deleteAIPersona`** | **Manage AI personas** |
| `CrestApps.OrchardCore.AI.ToolInstances` | `listAIToolInstances`, **`saveAIToolInstance`**, **`deleteAIToolInstance`** | **Manage AI tool instances** |
| `CrestApps.OrchardCore.AI.ConnectionManagement` | `listAIProviderConnections` | Keys are never shown or taken |
| `CrestApps.OrchardCore.AI.Chat.Api` | `listAIApiKeys`, **`saveAIApiKey`**, **`deleteAIApiKey`** | **Manage AI API keys** |
| `CrestApps.OrchardCore.AI.Chat` | **`deleteAIConversation`** | **Delete chat session** |
| `CrestApps.OrchardCore.AI.Chat.Analytics` | `queryChatSessionMetrics` |  |
| `CrestApps.OrchardCore.AI.Quality` | `summarizeAIQuality`, `listAITestCases`, `runAITests`, `listAIAlerts`, `listAITestRuns`, `createAITestCaseFromConversation` | **Manage AI tests, QA cohorts and alert rules**; `runAITests` costs model calls |
| `CrestApps.OrchardCore.AI.Mcp` | `listMcpConnections`, **`saveMcpConnection`**, **`deleteMcpConnection`** | **Manage MCP connections** |
| `CrestApps.OrchardCore.AI.Mcp.Server` | `listMcpPrompts`, `saveMcpPrompt`, **`deleteMcpPrompt`**, `listMcpResources`, **`saveMcpResource`**, **`deleteMcpResource`** | **Manage MCP prompts** |
| `CrestApps.OrchardCore.AI.A2A` | `listA2AConnections`, **`saveA2AConnection`**, **`deleteA2AConnection`** | **Manage Agent-to-Agent Connections** |
| `CrestApps.OrchardCore.AI.Memory` | **`clearAIUserMemory`** | **Clear AI memory** (own) or **Clear AI memory for other users** |
| `CrestApps.OrchardCore.AI` | `listRecords`, `getRecord`, `saveRecord`, **`deleteRecord`** | Generic record tools; the kind's own permission (see `orchardcore-ai-tools`) |

## Knowledge, reports and data

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.AI.DataSources` | `listAIDataSources`, **`saveAIDataSource`**, **`deleteAIDataSource`**, **`syncAIDataSource`**, `searchAIDataSource` | **Manage AI data sources** |
| `CrestApps.OrchardCore.AI.Documents.Profiles` | `listAIProfileDocuments` | **Manage AI profiles** |
| `CrestApps.OrchardCore.AI.FileSources` | `listAIFileSources`, **`saveAIFileSource`**, **`deleteAIFileSource`**, **`runAIFileSource`** | **Manage file sources** |
| `CrestApps.OrchardCore.AI.WebCrawlers` | `listAIWebCrawlers`, **`saveAIWebCrawler`**, **`deleteAIWebCrawler`**, **`runAIWebCrawler`** | **Manage web crawlers** |
| `CrestApps.OrchardCore.DataConnectors` | `listDataConnections`, **`saveDataConnection`**, `testDataConnection`, **`deleteDataConnection`**, `listDataConnectionResources`, `listConnectedDataSets`, `getConnectedDataSet`, `saveConnectedDataSet`, `refreshConnectedDataSet`, `previewConnectedDataSet`, **`deleteConnectedDataSet`** | **Manage data connections** |
| `CrestApps.OrchardCore.ContentTransfer` | `listContentTransferTypes`, `listContentTransferEntries`, `getContentTransferEntry`, `setContentImportState`, **`deleteContentTransferEntry`** |  |
| `CrestApps.OrchardCore.Reports` | `listReports`, `getReport`, `runReport`, `exportReport` | The report's own permission |
| `CrestApps.OrchardCore.Reports.Builder` | `listReportDataSets`, `getReportDataSetSchema`, `queryReportData`, `saveReportDesign`, **`shareReportDesign`**, `restoreReportDesignVersion`, **`deleteReportDesign`**, **`setReportShareLink`**, `listReportViews`, `saveReportView`, **`deleteReportView`**, `listReportGroups`, `saveReportGroup`, **`deleteReportGroup`** | **Build reports and manage own custom reports and views**, **Manage report groups** |
| `CrestApps.OrchardCore.Reports.Subscriptions` | `listReportSubscriptions`, **`saveReportSubscription`**, **`sendReportSubscription`**, **`deleteReportSubscription`** | **Manage report subscriptions** |
| `CrestApps.OrchardCore.Webhooks` | `listWebhooks`, `listWebhookEvents`, **`saveWebhook`**, **`rotateWebhookSecret`**, **`deleteWebhook`**, `listWebhookDeliveries`, **`sendWebhookDelivery`** | **Manage webhooks** |
| `CrestApps.OrchardCore.NLWeb` | `ask` | `QueryNLWeb`; only published items the caller may view |
| `CrestApps.OrchardCore.KnowledgeBase` | `searchKnowledgeBase`, `getKnowledgeArticle` | `ViewContent` |
| `CrestApps.OrchardCore.Timeline` | `getTimeline`, `addTimelineNote` |  |
| `CrestApps.OrchardCore.Approvals` | `listApprovalRequests`, `getApprovalRequest`, **`decideApprovalRequest`** | **View approval requests** |
| `CrestApps.OrchardCore.Learning.AI` | `getMyLearningProgress`, `getMyNextLesson`, `explainMyQuizResult`, `listOverdueLearners`, `listLearnersExpiringSoon` | `explainMyQuizResult` also needs `CrestApps.OrchardCore.Learning.Assessments` |
| `CrestApps.OrchardCore.Surveys.AI` | `list_surveys`, `get_survey_results`, `create_survey_draft` | Snake-case names; never publishes |
| `CrestApps.OrchardCore.Payroll.AI` | `payrollMyPayStatement`, `payrollPayRunChanges` | See `orchardcore-payroll` |

## Platform and parties

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.Users` | `findParty` | **Search users in user pickers** |
| `CrestApps.OrchardCore.Users.DisplayName` | `setUserDisplayName` | **Edit any user** |
| `CrestApps.OrchardCore.Users.Avatars` | `setUserAvatar` | **Manage Media** and **Edit any user** |
| `CrestApps.OrchardCore.ContentAccessControl` | `getContentItemAccessRoles`, **`setContentItemAccessRoles`** | **Restrict content** |
| `CrestApps.OrchardCore.Seo` | `getSchemaOrgOptions`, `configureContentTypeSchemaOrg`, `configureSiteStructuredData`, `getContentItemStructuredData` | `EditContentTypes`, **Manage the advanced SEO settings** |
| `CrestApps.OrchardCore.TenantHierarchy.Parent` (parent tenant) | `listChildTenants`, **`saveChildTenant`**, **`changeChildTenantState`**, **`removeChildTenant`**, **`restoreChildTenant`**, **`retryChildTenantSetup`**, **`discardChildTenant`**, `listChildTenantFeatures`, **`setChildTenantFeatures`**, `listChildTenantAccessGrants`, **`grantChildTenantAccess`**, **`revokeChildTenantAccess`** |  |
| `CrestApps.OrchardCore.TenantHierarchy.Platform` (Default tenant) | `getTenantHierarchyOverview`, **`saveParentTenant`**, **`changeParentTenantState`**, **`unmakeParentTenant`**, **`removeParentTenant`**, **`moveChildTenant`**, **`detachChildTenant`** | **Manage the tenant hierarchy** |
| `CrestApps.OrchardCore.TimeZones` | `listTimeZoneMaps` | **Manage time zone maps** |
| `CrestApps.OrchardCore.PhoneNumbers.Verifications` | `listPhoneNumberVerifications`, **`retryPhoneNumberVerifications`** |  |
| `CrestApps.OrchardCore.Geo` | `listServiceTerritories`, `saveServiceTerritory`, **`deleteServiceTerritory`**, **`findServiceTerritory`** | **Manage service territories** |
| `CrestApps.OrchardCore.Accounts` (+ `.Members`, `.Locations`, `.Team`) | `listAccounts`, `getAccount`, **`setAccountMembers`**, `saveAccountLocation`, **`deleteAccountLocation`**, `setAccountTeam` | Content permissions on the account |
| `CrestApps.OrchardCore.Accounts.B2B` | `getB2BAccountSummary`, **`saveB2BAccountSettings`**, **`configureB2BPunchout`**, `listPriceLists`, `savePriceList`, **`deletePriceList`** | **Manage B2B accounts** |
| `CrestApps.OrchardCore.Customers` (+ `.StoreCredit`, `.Loyalty`) | `listCustomers`, `getCustomer`, `saveCustomer`, `saveCustomerAddress`, **`deleteCustomerAddress`**, **`exportCustomerData`**, **`eraseCustomerData`**, **`adjustCustomerStoreCredit`**, **`adjustCustomerLoyaltyPoints`** | **View customers**, **Manage customers** |
| `CrestApps.OrchardCore.Teams` | `listTeamMembers` | **Manage teams**; teams are the `team` record kind |
| `CrestApps.OrchardCore.Skills` | `listSkills`, `saveSkill`, **`deleteSkill`**, `saveCertificationType`, **`deleteCertificationType`**, `getSubjectSkills`, `saveSkillAssignment`, `findSkillHolders`, `listCertificates`, `saveCertificate`, `setCertificateStatus`, **`deleteCertificate`** | **Manage skills and certifications** |
| `CrestApps.OrchardCore.Staff` | `staffFind`, `staffReportingLine`, `getStaffMember`, `saveStaffMember`, **`terminateStaffMember`**, **`deleteStaffMember`**, `listStaffCapabilities`, `saveStaffCapability`, **`deleteStaffCapability`** | **View staff**, **Manage staff** |

## Commerce

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.Commerce` | `getStoreSetupGuide`, **`runStoreSetupStep`** | **Set up the store** |
| `CrestApps.OrchardCore.Products` | `listProducts`, `updateProductPricing`, `saveProductVariants` | Content permissions, **Manage currencies** |
| `CrestApps.OrchardCore.Products.Feeds` | `getProductFeedStatus`, **`regenerateProductFeedKey`** | **Manage product feeds** |
| `CrestApps.OrchardCore.Inventory` | `listStockItems`, `getStockItem`, `adjustStock`, `transferStock`, `importStockCounts`, `syncInventory`, `listStockLocations`, `saveStockLocation`, **`deleteStockLocation`** | **View inventory**, **Manage inventory** |
| `CrestApps.OrchardCore.Inventory.PurchaseOrders` | `listPurchaseOrders`, `getPurchaseOrder`, `savePurchaseOrder`, `markPurchaseOrderOrdered`, `receivePurchaseOrder`, **`cancelPurchaseOrder`**, **`deletePurchaseOrder`** | **Manage inventory** |
| `CrestApps.OrchardCore.Checkout` | `listCoupons`, `getCoupon`, **`saveCoupon`**, **`deleteCoupon`**, **`generateCouponCodes`** | **Manage coupons**; `saveCoupon` always asks |
| `CrestApps.OrchardCore.Orders` | `listOrders`, `getOrder`, `previewRefund`, **`refundOrder`**, **`cancelOrder`**, **`resendOrderConfirmation`**, `saveDraftOrder`, **`sendOrderInvoice`**, `diagnoseOrder` | **Manage orders**; `previewRefund` issues the token `refundOrder` needs |
| `CrestApps.OrchardCore.Orders.Returns` | `listOrderReturns`, `getOrderReturn`, **`updateOrderReturnStatus`**, `receiveOrderReturn` | **Manage orders** |
| `CrestApps.OrchardCore.Orders.GiftCards` | `listGiftCards`, `getGiftCard`, **`issueGiftCard`**, `updateGiftCard`, **`adjustGiftCardBalance`**, **`emailGiftCard`** | **Manage gift cards** |
| `CrestApps.OrchardCore.Shipping` | `getOrderFulfillment`, `createShipment`, **`shipShipment`**, `updateShipmentStatus`, **`deleteShipment`**, `getShipmentLabelRates`, **`buyShipmentLabel`**, `testShippingRates` | **Ship orders and update their shipments**; `testShippingRates` needs **Manage shipping zones, methods and settings** |
| `CrestApps.OrchardCore.Fulfillment` | `listFulfillmentRequests`, **`sendOrderToFulfillmentPartners`** | **Ship orders and update their shipments** |
| `CrestApps.OrchardCore.Stripe` | `getStripeConnectionStatus`, **`disconnectStripe`** | **Manage Stripe settings** |
| `CrestApps.OrchardCore.Transactions` | `listTransactions`, `getTransaction`, **`recordTransactionPayment`**, `previewTransactionAction`, **`reverseTransactionEntry`**, **`applyTransactionCredit`**, **`adjustTransaction`**, **`cancelTransaction`**, **`cancelTransactionAutoCharge`**, **`sendTransactionNotice`**, `addTransactionNote`, `setPartyCollectionSettings` | **Manage transactions**; `previewTransactionAction` token first; `applyTransactionCredit` also needs `CrestApps.OrchardCore.Customers.StoreCredit` |
| `CrestApps.OrchardCore.Transactions` + `CrestApps.OrchardCore.Checkout` | `listPayments`, **`refundPayment`**, `listRefunds`, **`resolveRefund`**, `listPaymentIssues`, `resolvePaymentIssue` | **Manage payments and refunds** |
| `CrestApps.OrchardCore.Invoicing` (+ `.Collections`) | `findInvoices`, `summarizeReceivables`, `draftInvoice`, `sendInvoiceReminder`, `getInvoice`, **`issueInvoice`**, **`decideInvoiceApproval`**, `previewInvoiceAction`, **`voidInvoice`**, **`writeOffInvoice`**, **`recordInvoicePayment`**, **`sendInvoiceStatement`** | **View invoices**, **Create invoices and change drafts**, **Issue invoices**, **Void and write off invoices**; `previewInvoiceAction` token first |
| `CrestApps.OrchardCore.Invoicing` (+ `.Estimates`, `.Recurring`) | `previewCreditNote`, **`issueCreditNote`**, `draftEstimate`, **`sendEstimate`**, `convertEstimateToInvoice`, **`pauseOrResumeRecurringPlan`** | `previewCreditNote` token first |
| `CrestApps.OrchardCore.PointOfSale` | `listRegisterShifts`, **`declareShiftTips`** | **Manage registers and shifts** |

## Commerce extensions

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.Subscriptions` | `listSubscriptions`, `getSubscription`, **`cancelSubscription`**, **`setSubscriptionPaused`** | **Manage subscriptions** |
| `CrestApps.OrchardCore.Subscriptions.Tenants` (Default tenant) | `listSiteProvisioningJobs`, `resolveSiteProvisioningJob` | **Manage subscriptions** |
| `CrestApps.OrchardCore.Subscriptions.Installments` | `listInstallmentPlans`, `getInstallmentPlan`, `createInstallmentPlan`, **`chargeInstallmentPayment`**, **`cancelInstallmentPlan`** | **Manage installment plans** |
| `CrestApps.OrchardCore.Memberships` | `listMemberships`, **`endMembership`** | **Manage memberships** |
| `CrestApps.OrchardCore.Marketplace` | `getVendor` | **Manage the marketplace** |
| `CrestApps.OrchardCore.Classifieds` | `listClassifieds`, **`moderateClassified`** | **Moderate posted listings** |
| `CrestApps.OrchardCore.Fundraising` | `getFundraisingCampaignProgress` | **Manage fundraising** |
| `CrestApps.OrchardCore.Downloads` | `listOrderDownloads`, `setOrderDownloadAccess` | **Manage digital files and downloads** |
| `CrestApps.OrchardCore.Reviews` | `listProductReviews`, `moderateProductReview`, **`deleteProductReview`** | **Moderate product reviews** |
| `CrestApps.OrchardCore.Marketing` | `getMarketingSegment`, **`sendMarketingCampaignTest`**, **`sendMarketingCampaign`**, `cancelMarketingCampaign` | **Manage marketing** |
| `CrestApps.OrchardCore.Bookings` | `listBookings`, `getBooking`, `completeBooking`, **`cancelBooking`**, **`chargeBookingBalance`**, `listBookingDates`, `saveBookingDate` | **Manage bookings** |
| `CrestApps.OrchardCore.AgenticCommerce` + `Products.Listing` + `Products.Feeds` | `searchStoreProducts`, `getStoreProduct`, `startStoreCheckout`, `addToStoreCart`, `getStoreCart` | Storefront tools, marked safe for anonymous visitors; never pay |
| `CrestApps.OrchardCore.AgenticCommerce` | `listAgentCheckouts` | **Manage AI agent platforms** |
| `CrestApps.OrchardCore.AgenticCommerce.Feeds` | `getAgentFeedStatus`, **`pushAgentFeeds`** | **Manage agent product feeds** |

## CRM, contact center and telephony

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.Omnichannel.Managements` | `listOmnichannelActivities`, `getOmnichannelActivity`, `completeOmnichannelActivity`, **`purgeOmnichannelActivities`**, `listActivityBatches`, `saveActivityBatch`, `previewActivityBatch`, **`loadActivityBatch`**, **`deleteActivityBatch`**, `saveOmnichannelCadence`, **`deleteOmnichannelRecord`**, `listSubjectFlows`, `saveSubjectAction`, `listNotInServiceNumbers`, `setNumberNotInService`, **`startAIActivity`**, `recordContactOptOut`, `checkContactConsent`, `cancelAIActivity` | **Manage activities**, **Manage activity batches** |
| `CrestApps.OrchardCore.Omnichannel.ChannelEndpoints` | **`saveOmnichannelAddress`** | **Manage channel endpoints** |
| `CrestApps.OrchardCore.Omnichannel.Crm` | `convertLead` |  |
| `CrestApps.OrchardCore.Omnichannel.Messaging` | `listMessagingConversations`, `getMessagingConversation`, **`sendMessagingMessage`**, `updateMessagingConversation`, `transferMessagingConversation`, `setMessagingAvailability`, `listMessagingBroadcasts`, **`sendMessagingBroadcast`** | **Use the messaging workspace** |
| `CrestApps.OrchardCore.Tickets` | `listTicketOptions`, `searchTickets`, `getTicket`, `createTicket`, `addTicketReply`, `updateTicket` | Acts within the caller's ticket permissions |
| `CrestApps.OrchardCore.ServiceLevels` | `listServiceLevelRisks`, `getServiceLevelTimers` | **Manage service level policies** |
| `CrestApps.OrchardCore.ContactCenter` | `listVoiceMedia`, `saveVoiceMedia`, **`resyncVoiceMedia`** |  |
| `CrestApps.OrchardCore.ContactCenter` + `OrchardCore.HealthChecks` | `getContactCenterHealth` |  |
| `CrestApps.OrchardCore.ContactCenter.Queues` | `saveContactCenterQueue`, **`deleteContactCenterRecord`** | Writes the `contactCenterQueue` kind |
| `CrestApps.OrchardCore.ContactCenter.EntryPoints` | `saveContactCenterEntryPoint` | Writes the `contactCenterEntryPoint` kind |
| `CrestApps.OrchardCore.ContactCenter.BusinessHours` | **`saveBusinessHoursCalendar`**, `checkBusinessHours` | Writes the `businessHoursCalendar` kind |
| `CrestApps.OrchardCore.ContactCenter.Agents` | `listContactCenterAgents`, **`saveContactCenterAgent`**, `getMyAgentWorkState`, `setContactCenterAgentState` | `saveContactCenterAgent` also needs `.AgentEntitlements` and `.Queues` |
| `CrestApps.OrchardCore.ContactCenter.Dialer` | `listCallbackRequests` |  |
| `CrestApps.OrchardCore.ContactCenter.Recording` | `listCallRecordings`, `getCallRecording`, **`shareCallRecording`**, **`eraseCallRecording`** |  |
| `CrestApps.OrchardCore.ContactCenter.InboundVoice` | `listSharedVoicemails`, `updateSharedVoicemail`, **`callBackSharedVoicemail`**, **`deleteSharedVoicemail`** |  |
| `CrestApps.OrchardCore.ContactCenter.Supervision` | `listLiveAIVoiceCalls`, `getLiveAIVoiceCallTranscript`, **`sendNoteToLiveAIVoiceCall`**, **`freeContactCenterAgent`**, `sendMessageToContactCenterAgent` |  |
| `CrestApps.OrchardCore.ContactCenter.IntervalStatistics` | `getIntervalStatisticsStatus`, `rebuildIntervalStatistics` |  |
| `CrestApps.OrchardCore.Telephony.SoftPhone.Core` | **`dialFromSoftPhone`** |  |
| `CrestApps.OrchardCore.Telnyx` | `getTelnyxConnectionStatus`, `listTelnyxNumbers`, `searchTelnyxAvailableNumbers`, **`setTelnyxNumberCallerName`** | **Manage telephony settings** |
| `CrestApps.OrchardCore.DncRegistry.Local` | `listLocalDncLists`, **`importLocalDncList`**, **`setLocalDncListImportState`**, **`deleteLocalDncList`** | **Manage DNC registry settings** |

## Operations and workforce

| Feature | Tools | Permission and notes |
| --- | --- | --- |
| `CrestApps.OrchardCore.Calendars` | `listCalendars`, `findCalendarEvents`, `findFreeTime`, `createCalendarEvent`, `moveCalendarEvent`, `cancelCalendarEvent`, `getCalendar`, **`saveCalendar`**, **`shareCalendar`**, **`deleteCalendar`**, `getCalendarEvent`, **`updateCalendarEvent`**, **`deleteCalendarEvent`**, **`respondToCalendarEvent`**, `listCalendarCategories`, `saveCalendarCategory`, **`deleteCalendarCategory`** | **Use calendars** |
| `CrestApps.OrchardCore.Calendars.Teams` | `getTeamAvailability` |  |
| `CrestApps.OrchardCore.Calendars.Feeds` | **`resetCalendarFeedAddress`** |  |
| `CrestApps.OrchardCore.Scheduling` | `listAppointmentTypes`, `findAppointmentSlots`, `bookAppointment`, `changeAppointment`, `listAppointments`, `getAppointment`, **`setAppointmentStatus`**, `getAppointmentType`, `saveAppointmentType`, **`deleteAppointmentType`**, `listAppointmentWaitlist`, `addToAppointmentWaitlist`, `removeFromAppointmentWaitlist` | **Manage appointments**, **Manage scheduling** |
| `CrestApps.OrchardCore.WorkOrders` | `listWorkOrders`, `updateWorkOrder`, `setWorkOrderStatus`, **`closeWorkOrder`**, `recordWorkOrderPartUsed`, `answerWorkOrderChecklist`, **`completeWorkOrder`**, `listWorkOrderSettings`, `getWorkOrderSetting`, `saveWorkOrderSetting`, **`deleteWorkOrderSetting`** |  |
| `CrestApps.OrchardCore.Agreements` | `getAgreementBalance` | **View agreements with accounts and their hours** |
| `CrestApps.OrchardCore.WorkOrders.Agreements` | `getServiceAgreement`, **`saveServiceAgreement`**, **`runServiceAgreement`**, **`deleteServiceAgreement`** |  |
| `CrestApps.OrchardCore.Dispatch` | `workOrderCreate`, `workOrderStatus`, `workOrderSummarize`, `dispatchFindTechnician`, `dispatchOptimizeAndExplain`, `dispatchRescheduleVisit`, `dispatchWhereIsMyTechnician`, `listVisits`, `getVisit`, `createVisits`, `updateVisit`, **`setVisitStatus`**, **`closeVisit`**, `getDispatchBoard`, `getFieldServiceKpis` |  |
| `CrestApps.OrchardCore.TimeTracker` | `getMyTimeStatus`, `clockMyTime`, `listTimeEntries`, `getTimeTotals`, `saveTimeEntry`, **`deleteTimeEntry`** | **Track one's own time** |
| `CrestApps.OrchardCore.Assets` | `listAssets`, `getAsset`, `recordAssetMeterReading` |  |
| `CrestApps.OrchardCore.Workforce` | `workforceWhoIsWorking`, `workforceMySchedule` |  |
| `CrestApps.OrchardCore.Workforce.TimeOff` | `workforceTimeOffBalance`, `workforceRequestTimeOff`, `listTimeOffRequests`, **`decideTimeOffRequest`**, `getWorkerTimeOff`, **`adjustTimeOffBalance`**, `assignTimeOffPolicy` |  |
| `CrestApps.OrchardCore.Workforce.TimeClock` | `listTimesheets`, `getTimesheet`, `prepareTimesheets`, **`decideTimesheet`**, **`saveTimesheetPunch`**, **`removeTimesheetPunch`**, **`addTimesheetLine`**, **`removeTimesheetLine`**, **`decidePunchCorrection`**, `listAttendanceExceptions`, `decideAttendanceException`, `getWorkerTimeClock` |  |
| `CrestApps.OrchardCore.Workforce.ShiftPlanning` | `workforceFindCover`, `workforceExplainViolations`, `listShiftSchedules`, `getShiftSchedule`, `createShiftSchedule`, `saveDraftShift`, `deleteDraftShift`, `fillShiftSchedule`, **`publishShiftSchedule`**, **`changePublishedShift`**, **`deleteShiftSchedule`**, `listOpenShifts`, **`postOpenShift`**, **`decideOpenShiftClaim`**, `cancelOpenShift`, `listShiftTrades`, **`createShiftTrade`**, **`decideShiftTrade`** |  |
| `CrestApps.OrchardCore.Workforce.ShiftPlanning` + `.Portal` | `listMyOpenShifts`, `claimOpenShift` | **Use the My Work portal** |
| `CrestApps.OrchardCore.Workforce.LaborRules` | `listLaborRuleOverrides`, `listPredictabilityPay`, **`decidePredictabilityPay`** |  |
| `CrestApps.OrchardCore.Workforce.Adherence` | `workforceOutOfAdherence`, `getAdherenceDay`, `listAdherenceExceptions`, `addAdherenceException`, `deleteAdherenceException` |  |
| `CrestApps.OrchardCore.Workforce.Intraday` | `getIntradayStatus`, `reforecastIntraday`, **`postIntradayOffer`**, `closeIntradayOffer` | **Manage forecasts** |
| `CrestApps.OrchardCore.Workforce.Forecasting` | `workforceForecastSummary`, `listForecasts`, `getForecast`, `getCapacityPlanProjection` | **Manage forecasts** |
| `CrestApps.OrchardCore.Workforce.ContactCenter` (+ `.TimeTracker`) | `createWorkersForAgents`, `getContactCenterTimeStages`, `saveContactCenterTimeStages` | The stage tools need `.TimeTracker` |

## In-conversation tools

These are registered `.Hidden()` and need only `CrestApps.OrchardCore.AI` with their own feature. A live AI call or text conversation adds them while it runs; never tick them on a profile.

| Feature | Tools |
| --- | --- |
| `CrestApps.OrchardCore.Omnichannel.Voice` | `endCall`, `pressKeys`, `collectSecureDigits` |
| `CrestApps.OrchardCore.Omnichannel.Managements` | `transferToLiveAgent` |
