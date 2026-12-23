---
name: orchardcore-waivers
description: Skill for the CrestApps Orchard Core Waivers and consent forms module (CrestApps.OrchardCore.Waivers) and its Waiver Signing Links feature. Covers WaiverDocument with published versions, re-sign intervals (days, months or a season), signing for oneself or for someone in one's care, typed and drawn signatures with AssentEvidence, withdrawal, IWaiverComplianceService to gate a registration or a check-in, WaiverLinks.Sign and the My waivers pages, IWaiverSignatureService, IWaiverSignatureObserver, IWaiverSigningLinkService for single-use links signed without an account, the Dependent party kind, permissions, personal data, and the WaiverDocuments and WaiverSignatures recipe and deployment steps. Use this skill when requests mention liability waivers, consent forms, media consent, a code of conduct to sign, parental consent, guardian signatures, or checking that a person signed before they take part. Strong matches include WaiversConstants, WaiverStanding, WaiverCompliance and WaiverSigningLinkCreate.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Waivers and Consent Forms

**Waivers** keeps the documents people sign, such as a liability waiver, a media consent or a code of conduct. A document's text is kept in versions; a new version can ask everyone to sign again, and an interval asks for a new signature every few days, months or season. A signed-in person signs for themself or for someone in their care, and other modules ask a service whether a person has signed what they need.

- Nothing in the box gates a registration or a check-in on a waiver. Call `IWaiverComplianceService` from your own module.
- Waivers are not contracts with accounts (Agreements) and not channel opt-ins (`orchardcore-consent`). Only the signing link feature builds on Signatures (`orchardcore-signatures`).

## Features

| Feature | ID | Depends on |
| --- | --- | --- |
| Waivers and Consent Forms | `CrestApps.OrchardCore.Waivers` (`WaiversConstants.Features.Waivers`) | `CrestApps.OrchardCore.Resources` |
| Waiver Signing Links | `CrestApps.OrchardCore.Waivers.SigningLinks` (`WaiversConstants.Features.SigningLinks`) | Waivers, `CrestApps.OrchardCore.Signatures` |

Install `CrestApps.OrchardCore.Waivers` in the web project. Reference `CrestApps.OrchardCore.Waivers.Abstractions` from a module that gates on waivers.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Waivers",
        "CrestApps.OrchardCore.Waivers.SigningLinks"
      ],
      "disable": []
    }
  ]
}
```

## Menus, pages and permissions

| Page | Address | Permission |
| --- | --- | --- |
| **Content > Waivers**, the documents | `Admin/waivers`, `Admin/waivers/edit/{id}` | `ManageWaivers` (Manage waiver and consent documents) |
| **Content > Signed waivers**, every signature with whether it still counts | `Admin/waivers/signatures`, `Admin/waivers/signatures/{id}` | `ViewWaiverSignatures` (View signed waivers and consents) |
| **Withdraw** on a signature, and **Request a signature** on a document's row | `Admin/waivers/{id}/request-signature` | `ManageWaiverSignatures` (Withdraw signed waivers and consents) |
| **My waivers** in the user menu | `waivers` | `SignWaivers` (Sign waivers and consents for yourself or someone in your care) |
| Signing page | `waivers/sign?documentId=&for=Kind:Id&documents=a,b&returnUrl=` | `SignWaivers` |

`ManageWaivers` implies `ManageWaiverSignatures`, which implies `ViewWaiverSignatures`. Administrator gets all four; Authenticated gets `SignWaivers`.

The editor has the cards **General**, **Signing**, **Text** and **Versions**. Saving a changed text publishes the next version. **Everyone signs the new version again** is on by default; clear it for a typo so earlier signatures still count.

## Records

- `WaiverDocument`: `Name` (unique), `Description`, `IsActive`, `SignatureMethods` (`Typed`, `Drawn` or both), `AllowSigningOnBehalf`, `ResignInterval` and `Versions`. The last version is the one people sign. Text is sanitized HTML.
- `WaiverResignInterval`: `Kind` `Never`, `Days` (1 to 3650), `Months` (1 to 120) or `Season` (`SeasonStartMonth`, `SeasonStartDay`, a day every year has), with `Value` for days and months.
- `WaiverSignature`: the document and `VersionNumber`, `SignedFor` (a `PartyRef`) and `SignedForName`, `SignerUserId`, `SignerName`, `Relationship` (`Self`, `Parent`, `LegalGuardian`, `Other`), `Method`, the typed or drawn signature, `SignedUtc`, `Evidence` (`AssentEvidence` with the SHA-256 of the text) and the withdrawal fields. A signature never changes; withdrawing keeps the record.

A document someone signed can't be deleted. Clear **In use** to retire it.

## Gate a feature on waivers

```csharp
using CrestApps.OrchardCore.Parties.Models;
using CrestApps.OrchardCore.Waivers;
using CrestApps.OrchardCore.Waivers.Services;
using Microsoft.AspNetCore.Mvc;

namespace MyModule.Controllers;

public sealed class RegistrationController : Controller
{
    private readonly IWaiverComplianceService _waivers;

    public RegistrationController(IWaiverComplianceService waivers)
    {
        _waivers = waivers;
    }

    public async Task<IActionResult> Register(string playerId, string liabilityId, string mediaId)
    {
        var compliance = await _waivers.CheckAsync(new PartyRef("Player", playerId), [liabilityId, mediaId], HttpContext.RequestAborted);

        if (!compliance.IsMet)
        {
            // The signing page walks through every document still needed, then returns here.
            return Redirect(Url.Content(WaiverLinks.Sign(compliance.Party, [liabilityId, mediaId], Url.Action(nameof(Register), new { playerId, liabilityId, mediaId }))));
        }

        return View();
    }
}
```

- `CheckAsync` without document ids asks about every active document. Ids of missing or retired documents are left out, so a retired waiver never blocks anyone.
- `compliance.Outstanding` lists the `WaiverStanding`s not met. `State` is `Signed`, `SignAgain` (with `SignAgainReason` `NewVersion` or `IntervalPassed`) or `NotSigned`; `ValidUntilUtc` tells when the signature stops counting.
- `HasSignedAsync` returns `IsMet` alone.
- Declare `WaiversConstants.Features.Waivers` as a manifest dependency, or register the gate in a startup with `[RequireFeatures(WaiversConstants.Features.Waivers)]`.

## Who a waiver is signed for

`SignedFor` is any party:

- The signer's own user (`User:{userId}`).
- A **dependent** (`WaiversConstants.DependentPartyKind`, `Dependent`): someone with no record on the site, such as a child. Pass `Dependent` with an empty id and the service makes one.
- A party of a kind your module keeps, such as a player. `IWaiverSignatureService.CanSignForAsync` allows it when the `IPartyMemberSource` of that kind says the user is a member, so register one with `services.AddPartyMemberSource<T>()` (see `orchardcore-crestapps-users`).

Sign from code only with `IWaiverSignatureService.SignAsync(WaiverSignRequest)`. It refuses a retired document, a version that isn't the current one, a typed name that differs from `SignerName`, and a drawing that isn't a PNG. `WithdrawAsync(signatureId, userId, reason)` withdraws one.

## Follow signatures

```csharp
using CrestApps.OrchardCore.Waivers.Models;
using CrestApps.OrchardCore.Waivers.Services;
using Microsoft.Extensions.Logging;

namespace MyModule.Services;

public sealed class WaiverLogObserver : IWaiverSignatureObserver
{
    private readonly ILogger _logger;

    public WaiverLogObserver(ILogger<WaiverLogObserver> logger)
    {
        _logger = logger;
    }

    public Task SignedAsync(WaiverSignature signature, WaiverDocument document, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Waiver {DocumentId} version {Version} was signed.", document.ItemId, signature.VersionNumber);

        return Task.CompletedTask;
    }
}

// Startup: services.AddScoped<IWaiverSignatureObserver, WaiverLogObserver>();
```

`WithdrawnAsync` is told of a withdrawal. The module adds no workflow events, AI tools or background tasks of its own; trigger a workflow from an observer when you need one.

## Signing links

With **Waiver Signing Links** on, a person signs without an account:

```csharp
var result = await _signingLinks.CreateAsync(new WaiverSigningLinkCreate
{
    DocumentId = waiver.ItemId,
    SignedFor = new PartyRef(PartyKinds.Customer, customer.ItemId),
    SignerName = customer.Name,
    SignerEmail = customer.Email,
    SendEmail = true,
});
```

- Leave `SendEmail` off to use the link in the result yourself. `Relationship`, `Message` and `Lifetime` are optional.
- Always use `IWaiverSigningLinkService`, never a signature request of your own: only its requests say who the waiver is for.
- The signature is of the version that was sent, even when a newer one was published since.
- Track, revoke and retry links under **Content > Signature requests**.
- A waiver with an open or signed link can't be deleted from its page. Don't delete one while the feature is off and links are open.

## Recipes and deployment

`WaiverDocuments` carries documents (`Documents`) and `WaiverSignatures` carries signatures (`Signatures`), matched by `ItemId`; leave it out to create a record. The **Waiver documents** and **Waiver signatures** deployment steps export every record.

```json
{
  "steps": [
    {
      "name": "WaiverDocuments",
      "Documents": [
        {
          "Name": "Liability waiver",
          "Description": "Read and sign before your first activity.",
          "IsActive": true,
          "SignatureMethods": "Typed, Drawn",
          "AllowSigningOnBehalf": true,
          "ResignInterval": { "Kind": "Season", "SeasonStartMonth": 9, "SeasonStartDay": 1 },
          "Versions": [
            { "Number": 1, "Body": "<p>I understand the risks of the activities.</p>", "RequiresResign": true }
          ]
        }
      ]
    }
  ]
}
```

A signature entry needs `DocumentId`, `VersionNumber`, `SignedFor` (`Kind`, `Id`), `SignerName` and `SignedUtc`. Give the document an `ItemId` when a recipe also imports its signatures. Keep an exported `Evidence` unchanged.

## Personal data

`WaiverPersonalDataContributor` exports the signatures a user made and those made for them. An erasure keeps the document, version, time, relationship and text hash, and removes names, drawing, browser and address. If a liability waiver must be kept with the signer's name, don't run the erasure before a lawyer agrees. A waiver signed through a link by someone without an account is found through its signature request instead.

## Troubleshooting

| Symptom | Cause |
| --- | --- |
| Everyone must sign again after a typo fix | **Everyone signs the new version again** was left on. |
| A guardian can't sign for a player | The document doesn't allow it, or no `IPartyMemberSource` of that kind lists the guardian. |
| Compliance is met though nobody signed | The document is retired, or the ids passed don't exist. |
| **Delete** is refused | Someone signed the document, or a link is open. Retire it. |
| A signed link brought no waiver signature | The signing links feature was off. Turn it on within about a week, or use **Try again now** on the signature request. |
| **Withdraw** is missing | It needs `ManageWaiverSignatures`; viewing is not enough. |

Related skills: `orchardcore-signatures`, `orchardcore-crestapps-users` (parties and personal data), `orchardcore-memberships` (check-in), `orchardcore-bookings` (attendees), `orchardcore-attachments`, `orchardcore-crestapps-resources` (the `SignaturePad` shape).
