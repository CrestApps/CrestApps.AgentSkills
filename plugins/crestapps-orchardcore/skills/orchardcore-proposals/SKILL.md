---
name: orchardcore-proposals
description: Skill for the CrestApps Orchard Core Proposals module (CrestApps.OrchardCore.Proposals), estimates a client signs online that become an active agreement and its first invoice. Covers ProposalTerms on an Estimate, freezing the offer when it is sent, Liquid terms with merge fields, the master agreement (a waiver document), the /proposals/view signing page, IProposalConversionService (ConvertAsync, CloseAsync), IProposalRenewalService and agreements that renew by a proposal, IProposalObserver, ProposalSettings in the Settings recipe step, the Unsigned proposal follow-up, the Proposal Converted workflow event and the Contract to cash workflows recipe. Use this skill when requests mention proposals, quotes signed online, statements of work, onboarding after a signature, renewal proposals, or the whole path from proposal to payment. Strong matches include ProposalOffer, ProposalConversion, ProposalConvertedEvent, MasterAgreementDocumentId, SendRenewalProposals and ContractToCashWorkflows.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Proposals

## An Estimate the Client Signs, Then an Agreement and an Invoice

You are an Orchard Core expert. Generate accurate setup, recipes and code for the CrestApps Proposals module. A proposal is an Invoicing estimate with more kept on it: no second quote record, number or list. Signing it creates one active agreement (`orchardcore-agreements`), billed by Agreement Billing (`orchardcore-agreement-billing`), and the first invoice (`orchardcore-invoicing`).

### Guidelines

- Install `CrestApps.OrchardCore.Proposals` in the web/startup project. Reference `CrestApps.OrchardCore.Proposals.Abstractions` from your module.
- Everything after sending reads the frozen offer. To change a sent proposal use **Revise**, which replaces the link.
- The recurring lines go in one section, which becomes the agreement. One-time lines go on the first invoice. For two agreements send two proposals.
- Import the master agreement's waiver document before `ProposalSettings` names it. For business clients it must allow signing for someone else.
- Never convert by hand in a workflow: react to **Proposal Converted** or an `IProposalObserver`.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| Proposals (category Commerce) | `CrestApps.OrchardCore.Proposals` | Agreement Billing (`CrestApps.OrchardCore.Agreements.Invoicing`), Invoicing Estimates, Signatures, Waiver Signing Links |

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.Proposals", "CrestApps.OrchardCore.FollowUps" ], "disable": [] },
    {
      "name": "Settings",
      "ProposalSettings": {
        "MasterAgreementDocumentId": "4xmasteragreement000000000",
        "SendRenewalProposals": false
      }
    }
  ]
}
```

The **Proposal settings** deployment step exports `ProposalSettings`. Proposals travel as estimates (the `Estimates` step).

## Pages and Permissions

| Page | Permission |
|---|---|
| **Commerce > Estimates**: the **Online signature** and **Agreement** cards of a draft, the **Proposal** card of a sent one | **Manage estimates** |
| **Settings > Proposals** (group `proposals`): **Master agreement**, **Send renewal proposals by themselves** | `ManageProposalSettings` (Manage the proposal settings) |
| `/proposals/view/{token}`: the client reads and signs; the estimate's own link redirects here | The link |

Sending a proposal that becomes an agreement also needs **Manage agreements with accounts** (or **Renew, amend and top up agreements** for a renewal). Charging automatically, issuing the first invoice, or a start before today on an agreement charged automatically needs **Issue invoices**. Fields a person may not set are read-only, and sending checks again.

## Parts Kept on the Estimate

Read them with `estimate.GetProposalTerms()`, `GetProposalOffer()`, `GetProposalSigning()` and `GetProposalConversion()`.

| Part | Written | Holds |
|---|---|---|
| `ProposalTerms` | While it is a draft | `RequiresSignature`, `AgreementTypeId`, `AgreementName`, `StartDate` (empty starts when signed), `TermMonths` (120 at most) or `RunsUntilCanceled`, `IncludedHours` with `IncludedHoursPeriod`, `OverageRate`, `Renewal`, `RenewalUpliftPercent`, `RenewalTermMonths`, `CollectionMode`, `DeductPrepayments`, `IssueFirstInvoice`, the signer, `RenewsAgreementId` |
| `ProposalOffer` | Once, when sent | The whole agreement as JSON, the filled-in terms, the charges, the document and its fingerprint (printed as **Document code**) |
| `ProposalSigning` | When the client first opens it | The signature requests of the proposal and the master agreement |
| `ProposalConversion` | When signed | How far the conversion is, its next try and what it made |

What `ProposalTerms` leaves empty comes from the agreement type, except the type's recurring lines and milestones, which are left out because the client isn't shown them.

Merge fields for the terms (restricted Liquid): `{{ Client.Name }}`, `{{ Client.SignerName }}`, `{{ Client.Email }}`, `{{ Proposal.Number }}`, `{{ Proposal.Date }}`, `{{ Proposal.ValidUntil }}`, `{{ Proposal.OneTimeTotal }}`, `{{ Plan.Name }}`, `{{ Plan.Price }}`, `{{ Plan.IncludedHours }}`, `{{ Plan.OverageRate }}`, `{{ Term.StartDate }}`, `{{ Term.Length }}`, `{{ Term.Renewal }}`. A field that doesn't exist or has nothing to say stops the send and is named.

## Signing and Conversion

- The page takes one signature for the proposal and, when this client hasn't signed its current version, the master agreement. Nothing is converted until both are signed.
- **Mark accepted** is refused for a proposal. Once signed it can't be withdrawn, declined, revised or expired.
- `IProposalConversionService.ConvertAsync(estimateId)` runs after signing, and again from the **Signed proposals** background task (every two minutes). It checks the signature and fingerprint, renews or creates and activates the agreement, accepts the estimate, makes the first invoice once (less prepayments), starts the billing, issues the invoice when asked and its total matches, then tells the observers. A step that fails is tried again after 2, 4, 8 minutes and so on, up to every 6 hours; **Try again now** runs it at once.
- `CloseAsync(estimateId, reason, userId)` (**Close without an agreement**) ends a signed proposal that can't be converted. It needs **Manage estimates** and **Manage agreements with accounts**, can't be undone, and e-mails the client (kind `ProposalClosed`).

```csharp
public sealed class ProposalOnboarding : IProposalObserver
{
    private readonly IOnboardingStore _onboarding;

    public ProposalOnboarding(IOnboardingStore onboarding)
    {
        _onboarding = onboarding;
    }

    // Can be told again: do nothing the second time.
    public Task ConvertedAsync(Estimate estimate, ProposalConversion conversion, CancellationToken cancellationToken = default)
        => _onboarding.CreateOnceAsync(estimate.ItemId, cancellationToken);
}

// Startup: services.TryAddEnumerable(ServiceDescriptor.Scoped<IProposalObserver, ProposalOnboarding>());
```

A module that keeps terms on an agreement shows them in the signed document with `IAgreementPartDescriber.DescribeTermsAsync`.

## Renew by a Proposal

Set `RenewalPolicy.ByProposal` on an agreement or its type (**Renew by a proposal the client signs**), never together with `AutoRenew`. Within the agreement's notice, `IProposalRenewalService.CreateAsync(agreementId)` drafts the next term with the uplift. `SendRenewalProposals` sends it at once, except one a person changed, one without a signer's e-mail address, or a late one that would charge automatically for past days; then the account manager is notified. Signing renews the agreement as a new version. Without a signature it expires. **Create the renewal proposal** on the agreement makes it earlier.

## Follow-ups and Workflows

- With Follow-ups on, the kind `ProposalFollowUp` (**Unsigned proposal**) e-mails the signer 2, 5 and 10 days after sending (see `orchardcore-follow-ups`).
- **Proposal Converted** (`ProposalConvertedEvent`, category Invoicing) gives `EstimateId`, `Number`, `Client` (such as `Account:4d33…`), `SignerName`, `SignerEmail`, `SignedUtc`, `AgreementId`, `InvoiceId` and `RenewsAgreementId`, correlated by the estimate's id.
- The **Contract to cash workflows** recipe (`ContractToCashWorkflows`, **Tools > Recipes**) adds five example workflows, turned off. The whole path, the setup order and these workflows are in [references/contract-to-cash.md](references/contract-to-cash.md).

## Troubleshooting

| Symptom | Check |
|---|---|
| It can't be sent | The message names it: a merge field, recurring lines in two sections, a line that can't be billed at its shown amount, a missing permission, or prices that include tax differently from Invoicing's settings. |
| Signed but no agreement | The master agreement still waits for its signature, or the **Proposal** card shows the reason of the last try. |
| The first invoice stayed a draft | **Issue the first invoice when the client signs** is off, or its total isn't the one signed. |
| Nothing is billed for the agreement | It was suspended, canceled or deleted before its billing started; the card says so. |
| No reminders | Follow-ups is off, or the signer opted out of e-mail. |

Related skills: `orchardcore-invoicing`, `orchardcore-agreements`, `orchardcore-agreement-billing`, `orchardcore-signatures`, `orchardcore-follow-ups`, `orchardcore-accounts`.
