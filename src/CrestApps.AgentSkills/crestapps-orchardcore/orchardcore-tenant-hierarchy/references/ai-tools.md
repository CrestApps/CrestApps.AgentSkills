# AI tools and agents

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

The **Tenant hierarchy agent** (`tenant-hierarchy-agent`) carries the child tenant tools in a parent. The **Parent tenants agent** (`parent-tenants-agent`) carries the `ManageTenantHierarchy` tools in the Default tenant.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `changeChildTenantState` | Suspends, resumes or reloads up to 50 child tenants, with an optional reason, or keeps ones suspended that a workflow suspended. | Security | `ManageChildTenants` |
| `changeParentTenantState` | Suspends a parent with its running children, or resumes it with the children suspended with it. | Security | `ManageTenantHierarchy` |
| `detachChildTenant` | Makes an orphaned child tenant an ordinary tenant. | Security | `ManageTenantHierarchy` |
| `discardChildTenant` | Discards a failed setup, or dismisses the entry of a child tenant the platform removed or moved. | Destructive | `CreateChildTenants` or `ManageChildTenants`, by action |
| `getTenantHierarchyOverview` | Shows the parent tenants with their children, the orphaned children, the tenants that can become parents, the database pools and whether the host guard is installed. | Read | `ManageTenantHierarchy` |
| `grantChildTenantAccess` | Lets a parent user or role enter one child tenant or every one, with child roles the Access screen offers. | Security | `ManageChildAccess` |
| `listChildTenantAccessGrants` | Lists who may enter every child tenant or one child tenant, with the parent roles and child roles a grant can use. | Read | `ManageChildAccess` |
| `listChildTenantFeatures` | Lists the features a running child tenant may change, with whether each is on. | Read | `ManageChildFeatures` |
| `listChildTenants` | Lists child tenants by text and state, optionally with the limits the platform allows. | Read | `ViewChildTenants` |
| `moveChildTenant` | Moves a child tenant to another parent, or gives an orphan a parent. | Security | `ManageTenantHierarchy` |
| `removeChildTenant` | Removes a suspended child tenant and its database, at once or after the grace period. | Destructive | `RemoveChildTenants` |
| `removeParentTenant` | Removes a suspended parent and all its children with their data. | Destructive | `ManageTenantHierarchy` |
| `restoreChildTenant` | Cancels a pending removal; the child tenant stays suspended. | Security | `RemoveChildTenants` |
| `retryChildTenantSetup` | Removes a failed child tenant and creates it again with the same name, address and recipe, and queues its setup. | Security | `CreateChildTenants` |
| `revokeChildTenantAccess` | Removes an access grant. | Security | `ManageChildAccess` |
| `saveChildTenant` | Creates a child tenant and queues its setup, or changes its name, slug and description. | Security | `CreateChildTenants` or `ManageChildTenants`, by action |
| `saveParentTenant` | Makes an ordinary tenant a parent (slug, display name, policy) or changes a parent's display name and policy. | Security | `ManageTenantHierarchy` |
| `setChildTenantFeatures` | Enables or disables features of a running child tenant. | Security | `ManageChildFeatures` |
| `unmakeParentTenant` | Turns a parent without children back into an ordinary tenant. | Security | `ManageTenantHierarchy` |

`removeChildTenant` needs the child's exact display name, and `removeParentTenant` the parent's exact tenant name. A new child's setup runs after the chat's reply ends; follow it with `listChildTenants`.
