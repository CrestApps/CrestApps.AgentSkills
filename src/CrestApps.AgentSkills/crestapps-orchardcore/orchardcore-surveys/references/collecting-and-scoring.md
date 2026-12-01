# Collecting, Scoring and Grading Surveys

Supporting detail for `orchardcore-surveys`.

## Collectors

| Kind | Behavior |
|---|---|
| `WebLink` | Public link `/s/{token}`; the first publish creates the default one (unless `Survey.NoDefaultWebLink`). Optional password (stored hashed), window, most responses, culture, hidden variable values. QR code at `admin/surveys/collectors/{id}/qr.svg`. |
| `Kiosk` | Shows the ending, then returns to the start; every response is an uncounted guest response, so it refuses signed-in visitors and can't resume, review or reopen. |
| `Invitation` | Personal links only (Survey Invitations); the list's own token is not a public link. |
| `Embed` | Used by Survey Embedding. |

A response runs in `?culture=` from the link, else the collector's culture, else the visitor's language.

## Respondent Limits and Uniqueness

`Access.Limits` (`RespondentLimits`): `Counts` (`Completed` or `Started`), `Total`, `PerDay`, `PerWeek`, `PerMonth`, `CooldownMinutes`, and `Uniqueness`:

| Uniqueness | Recognizes guests by |
|---|---|
| `SignedInUser` (default) | Invitation; other guests are not limited |
| `Invitation` | Invitation first, also for signed-in invitees |
| `Cookie` | Invitation, else the `sb` browser cookie (weak) |
| `None` | Nothing; only accounts are limited |

A voided response is still a used attempt; only deleting gives it back. Accommodations add attempts. `MaxResponses` caps completed responses of the survey or collector; quotas (`QuotaAction` `ScreenOut`, `CloseSurvey`, `None`) count matching completed responses and fire **Survey Quota Reached**.

## Anonymity

`Access.Anonymity` is `Identified` or `Anonymous`.

- Anonymous responses keep no user, party, IP address, invitation (only an HMAC seal), properties (except `ReturnText` and the local `ReturnUrl` path) or identifying context id. A context keeps its id only for kinds registered with `identifiesRespondent: false`.
- Limits count an HMAC of the respondent under the survey's anonymity secret (Data Protection ciphertext, never exported) in day-level `SurveyParticipation` records.
- Every output (reports, exports, responses list, API, data sets, grading, webhooks, workflows) follows the small-group rule: nothing shows below `Access.MinimumGroupSize` (never below **Smallest group size allowed**, 5 by default), small statuses are left out, and collector, version and context kind show as *Other* when too few responses share them. Anonymous responses get no number (a keyed code instead), are ordered by random id, and show days only, in the site's time zone.
- Anonymity can't change once real responses exist.

## Invitations

With **Survey Invitations**, an invitation collector invites site users (by user name, to their notifications), a user audience, a cohort or e-mail addresses, at most 5,000 recipients per **Invite**. Reminders (`SurveyReminder`) go every N days up to a count and stop on completion or when the survey or link closes. E-mails are checked against Outreach recipient policies (consent channel `Email`) through `ISurveyInvitationRecipientPolicy`; opted-out invitations get status **Opted out**. Every e-mail carries `/s/i/{token}/unsubscribe`, which records the opt-out with consent source `survey-invitations`. The site sends at most `InvitationEmailsPerDay` (default 2,000); the rest wait for the hourly reminder task. From code: `ISurveyInvitationService`, `ISurveyLinkService.CreateLinkAsync`.

## Embedding

With **Survey Embedding**: attach `SurveyPart` to a type (or use the `SurveyWidget` content type) to pick an open survey and one of its web links, shown inline, as a button or a link. The shortcode takes the token of an open web link, never a name or id:

```text
[survey token="k3h8w2q9" display="link"]
```

Invitation and kiosk tokens, and closed links, print nothing.

## Scoring

`SurveyDefinition.Scoring`: `Enabled`, `PassMarkPercent`, `DefaultPoints`, `NegativeMarking`, `ShowScoreToRespondent`, `FeedbackMode` (`Deferred`, or `Immediate` for **One at a time, then locked** with `/s/r/{responseId}/check/{questionId}`), `RoundingDecimals`, `ScoreFormula` (for example `[score:reading] * 2 + [score:writing]`).

A question key (`SurveyQuestion.Scoring`): `Points` (empty uses the default, 0 leaves it unscored), `PartialCredit`, `PenaltyPerWrong`, `CategoryId`, `ChoicePoints`, `CorrectChoiceIds`, `AcceptedAnswers`, `CaseSensitive`, `NumberAnswer`, `Tolerance`, `Pairs`, `CorrectFeedback`, `IncorrectFeedback`, per-choice feedback, `GraderGuidance`, and `Key` for custom types.

`ISurveyScoringEngine` scores shown questions at completion; hidden or skipped questions don't count; a question without automatic points (long text, file upload) leaves the response pending a grader, and a pending response never passes. The pass mark and score band use the unrounded percent. `SurveyPassRule` decides pass: a band marked passing or failing, else the pass mark; no pass mark makes no decision.

## Review Policy

`SurveyDefinition.Review` sets `ReviewShows` flags (`Score`, `Responses`, `RightAnswers`, `Feedback`, `GeneralFeedback`) for `During`, `ImmediatelyAfter`, `LaterWhileOpen` and `AfterClose`, and `ResultsVisibility` (`Never`, `AfterAnswer`, `AfterClose`, `Always`) for the totals page. With `Navigation.AllowEditAfterSubmit`, the score, right answers and feedback can't show while the survey is open (`edit-after-review`). `ISurveyReviewPolicy` applies the rules.

## Time Limits

`SurveyDefinition.Timing`: `TimeLimitMinutes`, `GraceSeconds` (default 5, 0 to 300), `AutoSubmitAtDeadline` (default on: submit what was saved; off: the response ends **Abandoned**). Pages may have their own `TimeLimitSeconds`. The **Survey deadlines** background task runs every minute; **Survey upkeep** hourly abandons idle responses (`IncompleteExpiryHours`, 168 by default) and applies retention (`Retention.Days` with `Delete` or `Anonymize`).

## Grading

`ISurveyGradingService`: `GradeAsync` (points per question, comments, feedback), `RecordScoringHelpAsync`, `RegradeAsync`, `RegradeVersionsAsync` (score older versions with another version's key), `ChangeScoreAsync` (a reason is required; kept as `ScoreOverride` until a regrade or reopen). Every change adds to the score history and raises `GradedAsync` or `ScoreChangedAsync`.

- The **Grading** queue lists completed responses with questions a person must score, in surveys the user may grade (global permission, owner, `ISurveyGradingScope`, `ISurveyAccessProvider`). A module that grades its own responses elsewhere registers `AddSurveyContextKindGradingQueue(kind)`; Learning does, so course quiz attempts wait under **Learning > Grading**.
- Nobody grades, voids or deletes their own response. Changing a given score also asks every `ISurveyScoreChangeCheck` (Learning adds **Override grades**).
- **Suggest a score with AI** (Surveys AI) suggests points and a comment; the grader decides.

## Accommodations

`SurveyOverride` gives a user or user audience, optionally in one context (an enrollment), extra minutes, extra attempts or another window, with a required reason, at `admin/surveys/{id}/overrides`. `ISurveyOverrideService.FindEffectiveAsync` combines them into the most generous. A response keeps what was granted at its start.

## Responses

Statuses: `InProgress`, `Completed`, `ScreenedOut`, `Abandoned`, `Voided`. A completed response can be reopened only when `Navigation.AllowEditAfterSubmit` is on (and before a timed response's deadline); it keeps its version. Test responses (from **Preview**) count nowhere and fire nothing. A response's uploaded files are attachments owned by the response; the hourly **Remove survey files no answer kept** task removes orphans.
