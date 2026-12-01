# Survey Question Types and Logic

Supporting detail for `orchardcore-surveys`.

## Built-in Question Types

Names are constants in `SurveyControlNames` and go in `SurveyQuestion.ControlType`.

| Name | Shown as | Category | Scored | Notes |
|---|---|---|---|---|
| `SingleChoice` | Single choice | Choice | Yes | Right choice or points per choice, other choice, carried-forward choices |
| `MultipleChoice` | Multiple choice | Choice | Yes | All or nothing or partial credit, penalties, exclusive and other choices |
| `Boolean` | Yes or no | Choice | Yes | Yes/no, true/false, toggle or consent box |
| `Ranking` | Ranking | Choice | Yes | Right order with partial credit; choices always start shuffled (the key is an order) |
| `ShortText` | Short text | Text | Yes | Accepted answers, with or without case |
| `LongText` | Long text | Text | By a grader | Word limits, grader guidance |
| `MultipleText` | Multiple text | Text | No | One text per row |
| `ContactInfo` | Contact information | Text | No | Kept out of the answer index; dropped on erasure |
| `Number` | Number | Number | Yes | Right number with a tolerance |
| `Slider` | Slider | Number | Yes | Answered only once moved |
| `ConstantSum` | Constant sum | Number | No | Numbers that add up to a total |
| `Date` | Date and time | Date | No | Date, time or both, with limits; answers are wall-clock values |
| `Rating` | Rating | Rating | No | Stars, numbers or smileys; presets `Nps` (0 to 10) and `Csat` (1 to 5) |
| `Matrix` | Matrix | Matrix | Yes | Rows by columns, one or several per row |
| `MatrixDropdown` | Drop-down matrix | Matrix | No | A drop-down in each cell |
| `Matching` | Matching | Assessment | Yes | Prompts matched to answers |
| `FillInBlanks` | Fill in the blanks | Assessment | Yes | Text with `[[answer\|other]]` blanks |
| `ChoiceBlanks` | Choose the missing words | Assessment | Yes | A drop-down of words per blank, with wrong words |
| `TextBlock` | Text block | Content | No | Text and media, nothing to answer |
| `Hidden` | Hidden value | Advanced | No | A variable's value, never shown to respondents |
| `Calculated` | Calculated value | Advanced | No | A formula over other answers |
| `Signature` | Signature | Advanced | No | Drawn on a canvas, saved as a file with Attachments |
| `FileUpload` | File upload | Files | By a grader | Only when the Attachments feature is on |

Choices have `Id`, `Value` (export value), `Text`, `ImageUrl`, `IsOther`, `IsExclusive`, `Pinned`, `Retired` and their own `Visibility`. Validation rules: `MinLength`, `MaxLength`, `Min`, `Max`, `Regex` (100 ms time limit), `Email`, `Url`, `Formula`.

A type declares `SurveyControlCapabilities` (`Answerable`, `UsesChoices`, `UsesRows`, `Scorable`, `ManuallyGraded`, `ConditionSource`, `SupportsOther`, `SupportsValidation`, `Aggregatable`, `StoresFiles`, `ClientScript`, `NotShownToRespondents`); the designer, runner and reports read the flags, never the name.

## Pools and Banks

A page pool shows each respondent `DrawCount` of its questions (0 shows all), optionally shuffled or evenly presented, and may draw from question banks by bank, tags and difficulty (at most 500 candidates per draw by default). Publishing copies the drawn bank questions into the version, so a bank edit needs a new publish. Re-importing a bank file (QTI, CSV, Excel, Moodle) updates questions by `SourceIdentifier` and keeps choice and row ids; **Check the file** runs the same matching as a dry run.

## Logic

Rules use the shared `ConditionRule` model (nested groups) and run on the server on every page post; `survey-runner.js` only spares a round trip.

| Condition source | Reads |
|---|---|
| `{questionId}`, `{questionId}.{rowId}` | An answer, or one row of it |
| `var:{name}` | A variable |
| `score`, `score:{categoryId}` | The response's score (set at completion, so only endings read it) |
| `context:{key}` | A value from an `ISurveyConditionSourceProvider` |
| `collector`, `culture` | The collector and culture of the response |

- `Visibility` on pages, questions and choices: `Always`, `ShowWhen` or `HideWhen` with a rule, plus an optional server-only `Formula`. Answers of questions that become hidden are removed.
- `RequiredWhen` and `EnabledWhen` on questions.
- Page `Branches` run in order after the page; the first that holds goes to a later page or an ending. Without a branch the next visible page follows.
- After the last page the response is scored, then the first ending whose condition holds is used (else the default). Ending outcome `ScreenedOut` ends the response as screened out. A redirect goes only to the site or an allowed host.
- Publishing refuses rules that read a later page, cycles, unknown sources or choices, and formulas that read later questions (`invalid-formula-source`).

## Piping and Endings

`{name}`, `{name.row}`, `{var:name}`, `{score}`, `{score:category}` and `{percent}` in titles, descriptions, choices, ending messages and redirect URLs show earlier answers, HTML-encoded (braces too). Ending messages are restricted Liquid (standard filters plus `date`, `format_date`, `local`, `utc`, `t`) with `Survey`, `Response`, `Answers` and `Score`, rendered before piping and then sanitized; another filter is a publish error (`ending-liquid`).

## Formulas and Variables

Formulas use Orchard Core's data pipeline formula language and read `[name]`, `[name.row]`, `[score]` and `[score:category]`, plus `SELECTED([question], value)`, `COUNTSELECTED([question])`, `ANSWERED([question])`, `SCORE('question name')` and `AGE([date])`. Add functions with `ISurveyExpressionFunctionProvider` (`Surveys.Core`). Hidden variables take their value from the consumer, then the link query string (only variables marked **From the link**), then the collector, then the default.

## Randomization

A response draws its plan once with a seed (page order, pool draws, question and choice shuffles, one question per screen) and keeps it, so refresh, back and resume show the same thing.

## Building a Custom Question Type

1. Reference `CrestApps.OrchardCore.Surveys.Core` and add `CrestApps.OrchardCore.Surveys` to your feature's `Dependencies`.
2. Write a settings class; mark key data `[SurveyKey]`.
3. Derive the handler from `SurveyControlHandlerBase<TSettings>` (or `SurveyChoiceControlHandlerBase<TSettings>`).
4. Register with `AddSurveyControl<T>(name, ...)` and a settings driver derived from `SurveyControlSettingsDisplayDriver<TSettings>`.
5. Add the views `SurveyControlSettings-{Name}.Edit.cshtml`, `SurveyControl-{Name}.Respond.cshtml` and `SurveyControl-{Name}.Review.cshtml` (display type last, since a dot in the name would otherwise be read as the display type).

```csharp
using CrestApps.OrchardCore.Surveys;
using CrestApps.OrchardCore.Surveys.Controls;
using CrestApps.OrchardCore.Surveys.Core.Controls;
using CrestApps.OrchardCore.Surveys.Core.Drivers;
using CrestApps.OrchardCore.Surveys.Models;
using Microsoft.Extensions.Localization;

public sealed class ThumbsSettings
{
    public string UpLabel { get; set; } = "Yes";

    public string DownLabel { get; set; } = "No";
}

public sealed class ThumbsControlHandler : SurveyControlHandlerBase<ThumbsSettings>
{
    public ThumbsControlHandler(IStringLocalizer<ThumbsControlHandler> stringLocalizer)
        : base(stringLocalizer)
    {
    }

    public override string ControlType => "Acme.Thumbs";

    public override string FormatAnswer(SurveyQuestion question, SurveyAnswer answer, SurveyFormatContext context)
        => answer?.Values.FirstOrDefault() switch
        {
            "up" => question.GetSettings<ThumbsSettings>().UpLabel,
            "down" => question.GetSettings<ThumbsSettings>().DownLabel,
            _ => string.Empty,
        };
}

public sealed class ThumbsSettingsDisplayDriver : SurveyControlSettingsDisplayDriver<ThumbsSettings>
{
    public ThumbsSettingsDisplayDriver(IStringLocalizer<ThumbsSettingsDisplayDriver> stringLocalizer)
        : base(stringLocalizer)
    {
    }

    protected override string ControlType => "Acme.Thumbs";

    // The base places the shape in its own card after the common cards; the view writes no card markup.
    protected override LocalizedString CardName => S["Thumbs settings"];
}

// Startup:
// services.AddSurveyControl<ThumbsControlHandler>("Acme.Thumbs", descriptor =>
// {
//     descriptor.DisplayName = LocalizationSource.Create<ThumbsControlHandler>("Thumbs up or down");
//     descriptor.Category = SurveyControlCategories.Rating;
//     descriptor.Icon = "fa-solid fa-thumbs-up";
//     descriptor.Capabilities = SurveyControlCapabilities.Answerable
//         | SurveyControlCapabilities.ConditionSource
//         | SurveyControlCapabilities.ClientScript;
//     descriptor.ScriptResourceName = "acme-survey-thumbs";
//     descriptor.SettingsType = typeof(ThumbsSettings);
// });
// services.AddDisplayDriver<SurveyQuestion, ThumbsSettingsDisplayDriver>();
```

- The name passed to `AddSurveyControl` and `ControlType` must match. Add `AddSurveyControlScorer<T>()` to score it and `AddSurveyControlAnalyzer<T>()` (with `Aggregatable`) for results.
- The Respond view's model is `SurveyControlViewModel` (`Question`, `Settings`, `Answer`, `Prefix` = `q.{questionId}`, `Choices`, `Errors`, `ReadOnly`, `InputId`, `HintId`, `ErrorId`). Use `fieldset`/`legend`, label every input, set the ARIA attributes, and work without JavaScript.
- A `ClientScript` type defines its script in a resource manifest; the runner adds it once per page. The script writes hidden inputs under the prefix and dispatches `survey:change` (bubbling, `detail: { questionId }`); listen to `survey:page-loaded` and mark wired controls with `data-survey-control-ready`.
- Handler members to override as needed: `Initialize`, `ValidateDefinitionAsync`, `PreparePresentation`, `GetRespondentSettings`, `ReadAnswerAsync`, `ValidateAnswerAsync`, `IsEmpty`, `GetConditionValue`, `GetFormulaValue`, `FormatAnswer`, `DescribeColumns`/`WriteColumns`, `GetIndexRows`, `RemovePersonalData` (return `null` for answers that name the person).
