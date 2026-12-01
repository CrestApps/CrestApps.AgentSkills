# Survey Recipes and Integrations

Supporting detail for `orchardcore-surveys`.

## A Published Quiz

A survey publishes on import when it carries `Versions` and `PublishedVersionNumber`. Version numbers the site already has are skipped (versions are immutable); there is no unpublishing by import. Ids are generated unique ids; keep the version's definition equal to the draft when you want no unpublished changes.

```json
{
  "steps": [
    {
      "name": "Surveys",
      "Surveys": [
        {
          "ItemId": "4qz0quizsample00000000000a1",
          "Name": "safety-quiz",
          "Title": "Safety quiz",
          "Kind": "Quiz",
          "Status": "Open",
          "Draft": {
            "Title": "Safety quiz",
            "Pages": [
              {
                "Id": "4f6gbtaea67hf06wk8qv10nyje",
                "Name": "page_1",
                "Questions": [
                  {
                    "Id": "43r6rdnwnfgvwk3yg3jqm8t8z4",
                    "Name": "q_exit",
                    "ControlType": "SingleChoice",
                    "Title": "Where do you go when the alarm sounds?",
                    "Required": true,
                    "ShuffleChoices": true,
                    "Choices": [
                      { "Id": "42kahc8j8a2syzbz5h2g6xtz3n", "Value": "assembly", "Text": "The assembly point" },
                      { "Id": "4hyxqn2hqwphtnnrdm4fh0atmt", "Value": "desk", "Text": "Back to my desk" }
                    ],
                    "Scoring": {
                      "Points": 1,
                      "CorrectChoiceIds": [ "42kahc8j8a2syzbz5h2g6xtz3n" ],
                      "IncorrectFeedback": "Always go to the assembly point."
                    }
                  }
                ]
              }
            ],
            "Endings": [
              { "Id": "4sw2ax49q5cm4ceq4y1q36w1cn", "Name": "done", "Title": "Thank you", "Outcome": "Completed", "IsDefault": true }
            ],
            "Scoring": { "Enabled": true, "PassMarkPercent": 80, "DefaultPoints": 1, "ShowScoreToRespondent": true },
            "Review": { "ImmediatelyAfter": "Score, Responses, RightAnswers, Feedback" },
            "Timing": { "TimeLimitMinutes": 10, "AutoSubmitAtDeadline": true }
          },
          "PublishedVersionNumber": 1,
          "Access": {
            "Audience": "SignedIn",
            "Anonymity": "Identified",
            "Limits": { "Total": 3, "Counts": "Completed", "Uniqueness": "SignedInUser" }
          },
          "Versions": [
            {
              "ItemId": "4v7w0q8mcsd27fgvfc8ynkfmjq",
              "Number": 1,
              "Definition": { "...": "the same definition as Draft" },
              "PublishedUtc": "2026-11-20T00:00:00Z",
              "Notes": "First version"
            }
          ],
          "Collectors": [
            { "ItemId": "49vqepxxeqn20r64sdvc4mkyq1", "Name": "Public link", "Kind": "WebLink", "Status": "Open", "IsDefault": true }
          ]
        }
      ]
    }
  ]
}
```

Replace `"...": "the same definition as Draft"` with the full definition; it is shortened here.

## Templates and Question Banks

```json
{
  "steps": [
    {
      "name": "SurveyTemplates",
      "Templates": [
        {
          "Name": "exit-interview",
          "Title": "Exit interview",
          "Description": "Why people leave.",
          "Kind": "Survey",
          "Icon": "fa-solid fa-door-open",
          "Position": 10,
          "Definition": {
            "Title": "Exit interview",
            "Pages": [
              {
                "Id": "4p1exitpage0000000000000001",
                "Name": "page_1",
                "Questions": [
                  { "Id": "4q1exitreason00000000000001", "Name": "q_reason", "ControlType": "LongText", "Title": "Why are you leaving?" }
                ]
              }
            ]
          }
        }
      ]
    },
    {
      "name": "SurveyQuestionBanks",
      "QuestionBanks": [
        {
          "ItemId": "4vqa6x2mwg88ptpsk78ar2mvjq",
          "Name": "general-knowledge",
          "Title": "General knowledge",
          "Tags": [ "sample" ],
          "Questions": [
            {
              "ItemId": "4zhh5pdmwj1vvys6xxx3vdm9hj",
              "SourceIdentifier": "gk-1",
              "Tags": [ "geography" ],
              "Difficulty": 2,
              "Question": {
                "Id": "4zhh5pdmwj1vvys6xxx3vdm9hj",
                "Name": "q_mountain",
                "ControlType": "ShortText",
                "Title": "What is the highest mountain on Earth?",
                "Scoring": { "Points": 1, "AcceptedAnswers": [ "Everest", "Mount Everest" ] }
              }
            }
          ]
        }
      ]
    }
  ]
}
```

- A module seeds its own templates with a `SurveyTemplates` step in a migration recipe (Learning Surveys seeds **Course feedback** this way), or offers them from code with `AddSurveyTemplateProvider<T>()`.
- Surveys and banks carry their owner as `OwnerUserName`. Responses name their collector by `CollectorName` and their user by `UserName`; anonymous responses travel without identity or number.
- The `SurveyDefinition` JSON schema (`SurveyDefinitionSchemaBuilder`) describes every member and each type's settings (`ISurveyControlSchemaProvider`); CrestApps Recipes publishes it for authors and AI tools.

## Workflow Inputs

Events fire after the save; test responses fire nothing; the correlation id is the response id (survey id for survey events). Response events filter by surveys, kinds, collectors and context kinds, with **Include changes made by workflows** off by default.

Inputs: `ResponseId`, `Number`, `Status`, `Grading`, `VersionNumber`, `AttemptNumber`, `UserId`, `Respondent`, `Context`, `ContextId`, `CompletedUtc`, `Score`, `MaxScore`, `Percent`, `Passed`, `Answers` (name to text), `AnswerValues` (name to raw values); survey events add `SurveyId`, `SurveyName`, `SurveyTitle`, `SurveyStatus`, `PublishedVersionNumber`; score events add `From`, `To`, `Reason`, `Change`. Anonymous responses carry no identity, days only, and start no workflow while their group is too small.

Task outcomes: **Create Survey Link**, **Send Survey Invitation**, **Close Survey**, **Open Survey**, **Grant Survey Accommodation** give `Done` or `Failed`; **Void Survey Response**, **Regrade Survey Response**, **Set Survey Response Property** also give `NotFound`. User settings take a user id, user name or e-mail (`UnknownUser` on failure). **Regrade Survey Response** runs no score change check.

## Reports and Data Sets

Reports (**Reports > Surveys**, Reports feature) use the `SurveyAnswerIndex` SQL aggregates, never loading every response:

| Report | Name |
|---|---|
| Survey Results | `survey-results` |
| Survey Responses | `survey-responses` (CSV and Excel export) |
| Quiz Results | `survey-scores` |
| Item Analysis | `survey-item-analysis` |
| Completion Funnel | `survey-funnel` |
| Survey Participation | `survey-participation` |
| Satisfaction Trend | `survey-trend` |
| Survey Activity | `survey-activity` (also a dashboard widget) |

Filter keys use `ReportFilter.*`, e.g. `/Admin/Reports/view/survey-results?ReportFilter.SurveyId={id}`. For custom layouts or color rules, design a report in the Report Builder on the `Surveys` data source, usually the wide `SurveyResponses_{surveyName}` data set. Incremental pipelines read `SurveyResponses` by `ModifiedUtc` and join on the response id. Learning adds `CourseId`, `CourseTitle` and `EnrollmentId` to `SurveyResponses` through an `ISurveyResponseFieldProvider`.

## API

With **Surveys API**, under `/api/surveys` on the `Api` scheme (`Cache-Control: no-store`, rate-limit group `Surveys.Respond`):

| Endpoint | Permission |
|---|---|
| `GET /api/surveys?skip=&take=` | Manage own surveys |
| `GET /api/surveys/{id}/definition?collector={token}&responseId={id}` | Respond to surveys |
| `GET /api/surveys/{id}/responses?skip=&take=` | View responses of the survey |
| `POST /api/surveys/responses` | Respond to surveys |
| `GET /api/surveys/responses/{responseId}` | Respond to surveys |
| `PUT /api/surveys/responses/{responseId}/pages/{pageId}` | Respond to surveys |
| `POST /api/surveys/responses/{responseId}/complete` | Respond to surveys |

```json
{
  "SurveyId": "43cxfrt81g8mm52kvve7jp02cq",
  "CollectorToken": null,
  "Context": "Ticket:4qk8m2",
  "Variables": { "source": "app" },
  "Culture": "en-US"
}
```

Answer a page with `{ "Answers": { "<questionId>": "9" }, "Direction": "Next" }` (`Next`, `Back`, `Finish`). A response that names no user returns a `resumeToken`; send it in `X-Survey-Resume-Token` on every later call. A `Context` is accepted only for kinds with an `ISurveyContextOwnershipCheck` that says the caller owns the record; `Variables` only fill hidden variables marked **From the link**.

## Surveys AI

Feature `CrestApps.OrchardCore.Surveys.AI`; prompt templates `surveys-score-answer`, `surveys-draft-survey`, `surveys-summarize-answers`, `surveys-translate`.

| Tool | Does |
|---|---|
| `list_surveys` | Surveys the user may manage |
| `get_survey_results` | Published-version results through each type's analyzer; written answers only with `includeWrittenAnswers`, returned as untrusted respondent text |
| `create_survey_draft` | Builds a definition from a prompt or document, checks it against the schema, saves a draft |

Pages: **Summarize Answers** (`admin/surveys/{id}/ai/summarize`, latest 200 answers to a written question), **Translate With AI** (`admin/surveys/{id}/ai/translate`, saves only if the draft didn't change meanwhile), and the **Suggest a score with AI** button on the grading page.

## Translations

`SurveyDefinition.Translations` maps culture to text key (`survey:title`, `page-title:{pageId}`, `title:{questionId}`, `choice:{questionId}:{choiceId}`, `ending-message:{endingId}`...) to text. The **Translations** page (`admin/surveys/{id}/translations`) edits them side by side, exports and imports a JSON file, and marks translations **Out of date** when the original changes (**Mark current** confirms one). Cultures fall back to their parent, then to the original.
