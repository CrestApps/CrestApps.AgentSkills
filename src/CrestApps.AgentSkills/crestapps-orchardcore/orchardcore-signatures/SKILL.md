---
name: orchardcore-signatures
description: Skill for the CrestApps Orchard Core Signatures module (CrestApps.OrchardCore.Signatures), e-signatures on any record without an account. Covers ISignatureRequestService and SignatureRequestCreate, single-use signing links, drawn, typed and click signatures, the shared AssentEvidence record and IAssentEvidenceFactory, the certificate PDF with its SHA-256 and font rules, ISignatureObserver, ISignatureOwnerProvider, ISignatureRequestEraser, Content > Signature requests, SignatureSettings through the Settings recipe step, the signing link e-mail kind, timeline entries and the Request Signature workflow task with its events. Use this skill when requests mention e-signatures, signing a document online, a signing link, proof of consent or acceptance, or a signed certificate. Strong matches include SignatureRequest, AssentCapture, AssentMethod, ISignatureCertificateService, SignatureCertificate, ManageSignatureRequests and ViewSignatureRequests.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Signatures

## Get Any Record Signed, With Evidence

You are an Orchard Core expert. Generate accurate setup and code for the CrestApps Signatures module. A module asks for a signature on any record; the person opens a link without an account, reads the document and draws, types or clicks to agree. The site keeps one evidence record and a certificate PDF.

### Guidelines

- Install `CrestApps.OrchardCore.Signatures` in the web/startup project.
- Reference `CrestApps.OrchardCore.Signatures.Abstractions` (models, contracts, `Add*` helpers) from your module, or `CrestApps.OrchardCore.Signatures.Core` for `AddSignaturesCore()` and `AddAssentEvidence()`.
- The service trusts its caller: check the user's permission before `CreateAsync`, `RevokeAsync` or `RenewLinkAsync`.
- `CreateAsync` saves your session before it sends the e-mail. Make the changes that belong with the request first.
- Encode visitor-typed values before you put them in an HTML `DocumentText`.
- Put nothing the person must agree to in `Message`: it isn't part of the document and its hash doesn't cover it.
- For waivers use the Waivers module's `IWaiverSigningLinkService`; for a proposal, `orchardcore-proposals`; for permission to charge, `orchardcore-payment-authorizations`.
- The evidence texts are not legal advice. Tell the user to have the consent text and retention reviewed by a lawyer.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| Signatures (category Organization) | `CrestApps.OrchardCore.Signatures` | CrestApps Resources, Attachments, Business Documents PDF |

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.Signatures" ], "disable": [] },
    {
      "name": "Settings",
      "SignatureSettings": {
        "RemoteAddressMode": "Hashed",
        "ConsentText": "By signing I agree to use an electronic signature.",
        "ConsentTextVersion": 2,
        "LinkLifetimeDays": 30
      }
    }
  ]
}
```

An e-mail provider is needed to send links. On several servers enable **Redis Lock**, because each request is signed under Orchard Core's distributed lock.

## Pages and Permissions

| Page | Address | Permission |
|---|---|---|
| Link in the e-mail | `/sign/{token}`, redirects to `/sign/document/{link}` | The link |
| Signed copy | `/sign/document/{link}/signed-copy` | The link, once signed |
| **Content > Signature requests** | `/Admin/signatures/requests` | `ViewSignatureRequests` |
| One request (**Send a new link**, **Revoke**, **Try again now**, **Download signed copy**) | `/Admin/signatures/requests/{id}` | `ViewSignatureRequests`; `ManageSignatureRequests` for the actions |
| **Settings > Signatures** (group `signatures`) | `/Admin/Settings/signatures` | `ManageSignatureRequests` |

| Permission | Label |
|---|---|
| `ManageSignatureRequests` | Manage signature requests |
| `ViewSignatureRequests` | View signature requests and their evidence (implied by the one above) |

Both go to Administrator by default. When the kind of the signed record has an `IAttachmentAccessProvider`, staff also need the right to read that record's files.

`SignatureSettings`: `RemoteAddressMode` (`Hashed` by default, `Encrypted`, `PlainText` or `Disabled`), `ConsentText` (empty uses the built-in text; the page raises the version when it changes), `ConsentTextVersion`, `LinkLifetimeDays` (1 to 3650, default 30).

## Ask for a Signature

```csharp
using CrestApps.OrchardCore.Records;
using CrestApps.OrchardCore.Signatures.Models;
using CrestApps.OrchardCore.Signatures.Services;

public sealed class ContractSigning
{
    private readonly ISignatureRequestService _signatureRequests;

    public ContractSigning(ISignatureRequestService signatureRequests)
    {
        _signatureRequests = signatureRequests;
    }

    public Task<SignatureRequestResult> SendAsync(string contractId, string title, string html, string name, string email)
        => _signatureRequests.CreateAsync(new SignatureRequestCreate
        {
            Owner = new RecordRef("ServiceContract", contractId),
            DocumentTitle = title,
            DocumentVersion = "3",
            DocumentText = html,
            DocumentIsHtml = true,
            Signer = new SignatureSigner { Name = name, Email = email },
            SendEmail = true,
        });
}
```

- `result.Succeeded`, `result.Errors`, `result.EmailSent`, and `result.SignUrl`, which is given only once. A lost link is replaced with `RenewLinkAsync(requestId, sendEmail)`; the earlier one stops working.
- The request keeps its own copy of the text with its SHA-256 (500,000 characters at most). HTML is sanitized and hidden content removed, so what is shown, hashed and printed is one text.
- `Methods` limits the ways to sign (`AssentMethod.Typed`, `Drawn`, `Click`); `ConsentText` and `Lifetime` override the settings; `Initialize` keeps your data on the request (`request.Put(...)`).
- Other members: `FindAsync`, `ListForOwnerAsync(owner)`, `RevokeAsync(requestId, userId, reason)`, `DeleteAsync`.
- Statuses: `Pending`, `Signed`, `Declined`, `Expired` (worked out from `ExpiresUtc`; ask `GetStatus(utcNow)`), `Revoked`.

## React to the Answer

```csharp
public sealed class ContractSignedObserver : ISignatureObserver
{
    private readonly IContractStore _contracts;

    public ContractSignedObserver(IContractStore contracts)
    {
        _contracts = contracts;
    }

    public async Task SignedAsync(SignatureRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Owner.Kind != "ServiceContract")
        {
            return;
        }

        // Safe to run twice: the store skips a request id it already recorded. Throw when it fails.
        await _contracts.MarkSignedAsync(request.Owner.Id, request.ItemId, request.Evidence.SignedUtc, cancellationToken);
    }
}

// Startup: services.AddSignatureObserver<ContractSignedObserver>();
```

`IContractStore` stands for your own store. Observers (`RequestedAsync`, `SignedAsync`, `DeclinedAsync`, `RevokedAsync`) run after the answer is saved, each in a scope of its own. One that throws is told again by the background task for about a week, so be idempotent. Return `true` from `RunsAfterResponse` for slow work.

| Seam | Register with | Use it to |
|---|---|---|
| `ISignatureOwnerProvider` (`OwnerKind`, `CanManageAsync`, `LinkShownAsync`) | `AddSignatureOwnerProvider<T>()` | Ask for a permission of your module too before staff revoke or renew |
| `ISignatureCertificateContributor` (`ContributeAsync(SignatureCertificateContext)`, with `Request` and `Document`) | `AddSignatureCertificateContributor<T>()` | Add sections to the certificate |
| `ISignatureRequestEraser` (`EraseAsync(SignatureRequest)`) | `AddSignatureRequestEraser<T>()` | Clear your data from never-signed requests on a personal data erasure |

## Evidence Without a Signing Link

A module with its own acceptance page keeps an `AssentEvidence` on its record. Call `services.AddAssentEvidence()` (Signatures.Core); the Signatures feature doesn't have to be on. Waivers and Invoicing's estimates do this.

```csharp
record.Evidence = await assentEvidenceFactory.CreateAsync(new AssentCapture
{
    Method = AssentMethod.Click,
    SignerName = model.Name,
    DocumentTitle = "Terms of sale",
    DocumentVersion = "2",
    DocumentText = terms,
    KeepDocumentText = true,
    RemoteAddress = remoteAddress,
    UserAgent = Request.Headers.UserAgent.ToString(),
});
```

Leave `ConsentText` out when the page showed the site's consent text, pass the page's own statement when it showed another, or an empty string when it showed none. Set `KeepDocumentText` when what the person saw is made of many values.

## The Certificate

- A PDF of the business document kind `SignatureCertificate`, kept as an encrypted attachment of the **signature request** (`RecordRef("SignatureRequest", id)`), written in the site's default culture.
- `ISignatureCertificateService.GetAsync` returns it or `null`; `VerifyAsync` compares the text and the signed copy with their SHA-256. Ask `request.HasSignedCopy()` before you show a download button.
- It is never made with a character missing. `request.CertificateProblem` is `MissingCharacters` (install a TrueType font that has them, then **Try again now**) or `UnsupportedText` (right-to-left, shaped scripts, emoji: no font helps). The signature stands either way.
- Minimal Linux containers have no fonts:

```dockerfile
RUN apt-get update && apt-get install -y --no-install-recommends fonts-liberation fonts-dejavu-core && rm -rf /var/lib/apt/lists/*
```

## Workflows, E-mail and Timeline

| Activity (category Signatures) | Notes |
|---|---|
| **Signature Requested** (`SignatureRequestedEvent`), **Document Signed** (`SignedEvent`), **Signature Declined** (`SignatureDeclinedEvent`) | Input `SignatureRequestId`, `OwnerKind`, `OwnerId`, `DocumentTitle`, `SignerName`, `SignerEmail`, `Status`, `DeclineReason` |
| **Request Signature** (`RequestSignatureTask`) | Liquid `OwnerKind`, `OwnerId`, `DocumentTitle`, `DocumentText` (HTML, values encoded), `SignerName`, `SignerEmail`; outcomes `Done`, `Not sent`, `Failed`. Not for waivers |

The e-mail is the templated kind `SignatureRequest` of the group `Signatures`, with `{{ Values.SignUrl }}`, `{{ Values.DocumentTitle }}` and `{{ Values.SignerName }}`. With **Timeline** on, the signed record gets an entry for each request, signature, decline and revocation.

## Deployment and Personal Data

- The **Signature settings** deployment step exports the settings. Requests are evidence tied to the site's keys; no step moves them.
- An erasure keeps signed requests whole and says how many; never-signed ones lose the person's data and are revoked. There is no retention period.

## Troubleshooting

| Symptom | Check |
|---|---|
| The e-mail didn't go out | `result.EmailSent` is false: no e-mail provider or address. The request and link still work. |
| "Someone else" message on the signing page | The visitor is signed in as another person than the signer. |
| The page asks to open the link again | The cookie lasts 8 hours, or another browser is used. |
| No signed copy | See `CertificateProblem` on the request's page; install a font. |
| An observer never ran | Its feature was off for over a week, or it returned because of the owner kind. Use **Try again now**. |
| A changed record doesn't change the request | By design: the request keeps the text it was sent with. Revoke it and send a new one. |

Related skills: `orchardcore-proposals`, `orchardcore-payment-authorizations`, `orchardcore-attachments`, `orchardcore-business-documents`, `orchardcore-timeline`, `orchardcore-invoicing`.
