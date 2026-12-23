# Banking Extension Examples

Register these from your module's `Startup` (or its `.Core` registration). The `Add*` helpers live in `CrestApps.OrchardCore.Banking.Abstractions` (`BankingServiceCollectionExtensions`, `ChecksServiceCollectionExtensions`, `DisbursementsServiceCollectionExtensions`) and `CrestApps.OrchardCore.Abstractions` (`AddSourceAccess`).

## Keep an account in use from being deleted

```csharp
using CrestApps.OrchardCore.Banking.Models;
using CrestApps.OrchardCore.Banking.Services;

public sealed class VendorBankAccountUsage : IBankAccountUsage
{
    private readonly IVendorStore _vendors;

    public VendorBankAccountUsage(IVendorStore vendors)
    {
        _vendors = vendors;
    }

    // Return null when nothing of this module points to the account.
    public async Task<string> GetUsageAsync(BankAccount account, CancellationToken cancellationToken = default)
    {
        var count = await _vendors.CountPayingToAsync(account.ItemId, cancellationToken);

        return count == 0 ? null : $"{count} vendor(s) are paid to this account.";
    }
}

// services.AddBankAccountUsage<VendorBankAccountUsage>();
```

## React to account changes

```csharp
using CrestApps.OrchardCore.Banking.Models;
using CrestApps.OrchardCore.Banking.Services;

public sealed class PayAccountChangedNotifier : IBankAccountObserver
{
    public Task OnChangedAsync(BankAccountChange change, CancellationToken cancellationToken = default)
    {
        if (change.Account.Owner.Kind != "Staff" || !change.Has(BankAccountChangeKind.NumberChanged))
        {
            return Task.CompletedTask;
        }

        // Send a security notice naming change.Actor. Never include the account number.
        return Task.CompletedTask;
    }
}

// services.AddBankAccountObserver<PayAccountChangedNotifier>();
```

## A verifier

The built-in ones are the prenote (Direct Deposit) and `SmallDeposits` (Bank Debits). Add your own for another way to check an account.

```csharp
using CrestApps.OrchardCore.Banking.Models;
using CrestApps.OrchardCore.Banking.Services;
using Microsoft.Extensions.Localization;

public sealed class CreditBureauVerifier : IBankAccountVerifier
{
    internal readonly IStringLocalizer S;

    public CreditBureauVerifier(IStringLocalizer<CreditBureauVerifier> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public string Name => "CreditBureau";

    public LocalizedString DisplayName => S["Credit bureau check"];

    public Task<BankAccountVerificationResult> StartAsync(BankAccount account, CancellationToken cancellationToken = default)
    {
        if (account.Currency != "USD")
        {
            return Task.FromResult(BankAccountVerificationResult.Refused("Only US dollar accounts can be checked this way."));
        }

        // Start the check, then return VerificationSent; confirm later with IBankAccountService.ChangeStatusAsync.
        return Task.FromResult(BankAccountVerificationResult.Started());
    }
}

// services.AddBankAccountVerifier<CreditBureauVerifier>();
```

## A disbursement provider

```csharp
using CrestApps.OrchardCore.Banking.Disbursements.Models;
using CrestApps.OrchardCore.Banking.Disbursements.Services;
using Microsoft.Extensions.Localization;

public sealed class WireTransferProvider : IDisbursementProvider
{
    internal readonly IStringLocalizer S;

    public WireTransferProvider(IStringLocalizer<WireTransferProvider> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public string Name => "Wire";

    public LocalizedString DisplayName => S["Wire transfer"];

    public string Method => "Wire";

    public async Task<DisbursementSubmitResult> SubmitAsync(DisbursementBatch batch, IReadOnlyList<Disbursement> disbursements, CancellationToken cancellationToken = default)
    {
        // Use batch.ItemId (or each disbursement's IdempotencyKey) as the idempotency key at the provider.
        var result = new DisbursementSubmitResult
        {
            Succeeded = true,
            ProviderReference = batch.ItemId,
        };

        foreach (var disbursement in disbursements)
        {
            result.Statuses[disbursement.ItemId] = DisbursementStatus.Submitted;
        }

        return await Task.FromResult(result);
    }
}

// services.AddDisbursementProvider<WireTransferProvider>();
```

Return `DisbursementSubmitResult.Failed("reason")` to refuse the whole batch (it reopens). A thrown exception leaves the batch `Releasing` until someone reopens it after checking with the provider. Optional members: `CheckBatchAsync` (why a batch can't be made), `CheckSettleAsync` (why it can't be recorded as paid yet) and `ListHeldAsync` (disbursements to leave as they are).

## A check voucher for your source kind

```csharp
using CrestApps.OrchardCore.Banking.Checks.Models;
using CrestApps.OrchardCore.Banking.Checks.Services;

public sealed class VendorPaymentVoucherSource : ICheckVoucherSource
{
    public string SourceKind => "VendorPayout";

    public Task<CheckVoucher> GetVoucherAsync(CheckRecord check, CancellationToken cancellationToken = default)
        => Task.FromResult(new CheckVoucher
        {
            Title = "Payment advice",
            Columns = ["Invoice", "Amount"],
            Lines =
            [
                new CheckVoucherLine { Label = check.Memo, Values = [check.Amount.ToString("N2")] },
                new CheckVoucherLine { Label = "Total", Values = [check.Amount.ToString("N2")], IsEmphasized = true },
            ],
        });
}

// services.AddCheckVoucherSource<VendorPaymentVoucherSource>();
```

A voucher is either one table (`Columns`, `Lines`) or `Sections` (`CheckVoucherSection`, each with its own `Title`, `Columns` and `Lines`), such as Payroll's pay stub: earnings (hours, rate, current, year to date), taxes and deductions (current, year to date), then net pay and its split. Up to six value columns fit; a long stub prints smaller to fit its third of the sheet. The voucher is built when the check prints, so data the source keeps in the check's `Properties` (edited before print) shows on it.

```csharp
public Task<CheckVoucher> GetVoucherAsync(CheckRecord check, CancellationToken cancellationToken = default)
    => Task.FromResult(new CheckVoucher
    {
        Title = "Remittance advice",
        Sections =
        [
            new CheckVoucherSection
            {
                Title = "Invoices paid",
                Columns = ["Amount"],
                Lines = [new CheckVoucherLine { Label = check.Memo, Values = [check.Amount.ToString("N2")] }],
            },
            new CheckVoucherSection
            {
                Title = "Total",
                Columns = ["Amount"],
                Lines = [new CheckVoucherLine { Label = "Paid", Values = [check.Amount.ToString("N2")], IsEmphasized = true }],
            },
        ],
    });
```

Write handlers and change handlers of checks (`AddCheckWriteHandler<T>()`, `AddCheckChangeHandler<T>()`) are in [checks-and-disbursements.md](checks-and-disbursements.md). Observers of checks and batches: `AddCheckObserver<T>()` (also told of edits, un-clears and spoiled sheets), `AddDisbursementObserver<T>()` (`OnChangedAsync(DisbursementChange)`, kinds `Created`, `Batched`, `Unbatched`, `Submitted`, `Settled`, `Returned`, `Failed`, `Canceled`, `Reversed`) and `AddDisbursementBatchObserver<T>()`.

## Who sees your checks and disbursements

```csharp
using System.Security.Claims;
using CrestApps.OrchardCore.SourceAccess;
using Microsoft.AspNetCore.Authorization;

public sealed class VendorPayoutSourceAccess : ISourceAccess
{
    private readonly IAuthorizationService _authorizationService;

    public VendorPayoutSourceAccess(IAuthorizationService authorizationService)
    {
        _authorizationService = authorizationService;
    }

    public string SourceKind => "VendorPayout";

    public async Task<SourceAccessScope> GetScopeAsync(ClaimsPrincipal user, SourceAccessLevel level, CancellationToken cancellationToken = default)
    {
        var permission = level == SourceAccessLevel.Manage ? VendorPermissions.PayVendors : VendorPermissions.ViewVendorPayouts;

        return await _authorizationService.AuthorizeAsync(user, permission)
            ? SourceAccessScope.All
            : SourceAccessScope.None;
    }
}

// services.AddSourceAccess<VendorPayoutSourceAccess>();
```

Return `SourceAccessScope.Of(scopes)` to allow only some `AccessScope` values (Payroll returns the employers in the user's payroll scope). The same seam limits approval requests of a type (see `orchardcore-approvals`).
