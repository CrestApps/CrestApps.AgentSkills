# Learning AI: Tutor, Tools, Authoring and Scoring Help

Supporting detail for `orchardcore-learning`. Module `CrestApps.OrchardCore.Learning.AI` (constants in `LearningAIConstants`, permissions in `LearningAIPermissions`, both in `Learning.AI.Abstractions`). It reuses AI profiles, profile templates, prompt templates, the AI Chat widget, memory, data sources and usage metering (usage purpose `Learning`); it adds no chat UI of its own.

| Feature | ID | Depends on |
|---|---|---|
| Learning Assistant | `CrestApps.OrchardCore.Learning.AI` | Learning, AI (`CrestApps.OrchardCore.AI`) |
| Learning Authoring Assistant | `CrestApps.OrchardCore.Learning.AI.Authoring` | Learning Assistant |

| Permission | Display name |
|---|---|
| `UseLearningAuthoringAssistant` | Use the learning authoring assistant |
| `UseLearningScoringHelp` | Use scoring help while grading |

## The Tutor

1. Create an AI profile from the **Learning tutor** profile template (id `learning-tutor`) under **Artificial intelligence > Profiles**. `LearningTutorTemplateApplicationHandler` marks it with `LearningTutorProfileMetadata { IsTutor = true }`; the **Learning tutor: answer only from the learner's own courses** checkbox in the **Learning tutor** card of the profile's **Knowledge** tab sets the same mark. In a recipe, the `CreateAIProfileFromTemplate` step runs the handler; otherwise set `Properties.LearningTutorProfileMetadata.IsTutor`.
2. Give the profile an AI data source over a content index holding `PageLesson`, `VideoLesson` and `FileLesson`.
3. Turn on the learning assistant switch (`LearningAssistantPart.Enabled`) on each course; it is off by default and a tutor retrieves nothing from a course while it is off.
4. Show the profile with the AI Chat widget, for example in a layer on the learner pages.

`LearningRetrievalFilter` (registered with `services.AddAIDataSourceResultFilter<T>()`) trims every data source search:

- Quizzes (`QuizLesson`, `QuizPart`, the `Quiz` kind) are dropped for every profile and person, including readers of answer keys, classified from the latest and the published version. Questions and question banks are Surveys records, not content items, so they are never in a content index. Keep quizzes out of knowledge base indexes all the same.
- A tutor keeps only course items whose kind is in `LearningAIOptions.TutorLessonKinds` (page, video, file by default), whose course has the switch on, and that the person may open through an **active enrollment**.
- Other profiles keep course items only when the person may view them and the course switch is on.

`LearningAIOptions` lives in the module project (namespace `CrestApps.OrchardCore.Learning.AI.Services`); kind names are `LearningConstants.CourseItemKinds` values.

```csharp
public sealed class TutorKindsStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<LearningAIOptions>(options => options.TutorLessonKinds.Add("Link"));
    }
}
```

## Learning AI Tools

Registered with `AddCoreAITool`, category **Learning**, selectable on any AI profile while `CrestApps.OrchardCore.AI.Agent` is on. The **Learning tutor agent** (`learning-tutor-agent`) carries the three learner tools.

| Tool | Permission and scope | Returns |
|---|---|---|
| `getMyLearningProgress` | `AccessLearning`; own enrollments | Status, progress, required items done, due date, access end, grade. Optional `courseId`. |
| `getMyNextLesson` | `AccessLearning`; own enrollments | First open, uncompleted item of an active course with its player link. Optional `courseId`. |
| `explainMyQuizResult` | `AccessLearning`; own quiz survey responses (registered only with Learning Assessments) | Score and review details only as the review settings of the attempt's survey version allow. `quiz`, optional `attempt`. |
| `listOverdueLearners` | `ViewLearnerRecords`; every course | Active enrollments past due. `take` 1 to 50. |
| `listLearnersExpiringSoon` | `ViewLearnerRecords`; every course | Active enrollments whose access ends within `days` (1 to 90, default 14). `take`. |

The two staff tools don't narrow the list to the learners of the person asking, so course staff without `ViewLearnerRecords` can't use them.

## Author Prompts

**Learning > Authoring assistant** (`/Admin/learning/ai/authoring`, feature Learning Authoring Assistant) saves drafts only, never publishes.

| Prompt | Template | Needs | Saves |
|---|---|---|---|
| Draft a course outline | `learning-draft-outline` | Edit a new course | Draft course with sections and a draft page lesson per item |
| Draft questions from a lesson | `learning-draft-questions` | Surveys, **Manage question banks** (a Surveys permission), view the lesson | Single choice, multiple choice, true/false, short text and essay questions in the chosen Surveys question bank, saved **retired** so no pool draws them until an author reviews them |
| Draft a rubric | `learning-draft-rubric` | Learning Coursework; edit a new rubric | Draft rubric |
| Translate a lesson | `learning-translate` | Edit the lesson | Draft clone with translated title and body (not added to the outline) |

`AuthoringDraftParser` reads the JSON strictly (12 sections of 10 lessons, 20 questions of 8 options, 10 criteria of 6 levels) and HTML-encodes model text. Without an AI deployment the page disables its buttons. Override the prompt templates like any other.

## Scoring Help

With the Authoring feature, the grading page of a coursework submission shows **Suggest a score** to people with `UseLearningScoringHelp` who may grade the work. It posts to `/Admin/learning/ai/scoring-help/submissions/{id}` (`LearningAIScoringHelpSubmission`), renders `learning-score-essay` with the rubric or points and the learner's text (never the name), and fills the form; it saves nothing. The next grade that grader saves is marked **AI-assisted** (`Submission.ScoringHelpGivenTo`, `Submission.AIAssisted`), decided on the server. AI never saves a grade or issues a certificate.

Quiz essays are graded on the Surveys grading page, whose scoring help is the **Suggest a score with AI** button of the Surveys AI feature (`orchardcore-surveys`); Learning AI has no quiz scoring route.

Other modules add help to grading pages with a display driver for `GradingAssistContext` (`IDisplayManager<GradingAssistContext>`, display type `Detail`); its only kind is `Submission`.

## AI Data Sources Result Filter

`IAIDataSourceResultFilter.FilterAsync(AIDataSourceResultFilterContext, IReadOnlyList<DataSourceSearchResult>)` (in `CrestApps.OrchardCore.AI.Core.DataSources`) lets any module keep only the chunks a request may receive. Register with `services.AddAIDataSourceResultFilter<T>()`; a module registering its own provider's content manager later calls `services.DecorateDataSourceContentManagers()`. With filters, searches over-fetch (`AIDataSourceResultFilterOptions.OverfetchFactor` 4, `MaxCandidates` 200).
