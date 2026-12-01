# Moodle Import

Supporting detail for `orchardcore-learning-assessments`. Moodle backups are a Content Transfer file format (`MoodleFileFormatProvider`): files go through **Content > Import** (the **Course** type's import page) with the same background import, progress, failed rows and permissions as a spreadsheet. There is no Moodle export. QTI files are not a Learning format: they import into Surveys question banks with the Surveys **QTI Question Import** feature (`CrestApps.OrchardCore.Surveys.Qti`, see `orchardcore-surveys`).

Feature `CrestApps.OrchardCore.Learning.Assessments.MoodleImport` (Learning Assessments, Learning SCORM Packages, Course Categories, Content Transfer, Media). One `.mbz` backup (zip or Moodle 2.6+ tar.gz) is one course. Rows may be Course, Learning package, Quiz, File lesson, Link lesson, Page lesson and Text, plus Coursework, Feedback survey and Choice while their features are on (`MoodleRowTypeProvider`); the importer needs the right to import each.

Limits (`MoodleImportOptions`, shell configuration section `CrestApps:Learning:MoodleImport`, so `OrchardCore:CrestApps:Learning:MoodleImport` in appsettings): `MaxEntries` 100,000, `MaxExpandedBytes` 5 GB, `MaxXmlCharacters` 100 million. The archive is extracted with the learning package archive rules (`PackageArchiveExtractor`, `ExtractTarGz`), XML is read with DTDs prohibited and no resolver, and an enrolment password is never read.

| Moodle | Becomes |
|---|---|
| Course | Title, summary, code, dates, category (found by name or created), enrolment and completion |
| Course picture | `Cover` media field |
| Sections | Outline sections `moodle-<section id>` |
| `scorm` | Learning package through `LearningPackageImporter` (new window, attempt limit and grading method kept) |
| `imscp` | Learning package that completes when viewed |
| `quiz` | Quiz whose owned survey gets the time limit, attempt limit, navigation, dates, pass mark, questions per page, immediate feedback and review options (`MoodleQuizSettings`); the grading method goes on `QuizPart`. Fixed questions in slot order; random slots become question pools drawing from the category's Surveys question bank. The survey is published when the import publishes. |
| Questions | `MoodleQuestionMapper` (`Learning.Assessments.Core`) maps to the QTI item model and the Surveys `QtiQuestionMapper` turns them into survey questions, in a Surveys question bank per Moodle question category (titled after the course and category). Question ids come from the Moodle source, so importing again keeps given answers. |
| `resource`, `url`, `page`, `label` | File lesson, Link lesson, Page lesson, Text item |
| `assign` | Coursework (sign-off when neither text nor files) |
| `feedback`, `choice` | Feedback survey, Choice; the questions, anonymity, change of answer and close date go on the item's owned survey (`MoodleSurveys`) |

- **Question kinds**: multiple choice becomes single or multiple choice (partial credit for several right answers); true/false, short answer, numerical (with tolerance), essay (grader information as guidance) and matching keep their kind; a multiple choice with no answer worth points becomes an ungraded question; drag into text and gap select keep their kind with unused choices as distractors; a description is worth nothing.
- **Enrolment**: self with a key becomes `Key` (the key is never imported; set one), self without key `Open`, manual only `Closed`, `apply` plugin `Approval`; a self enrolment duration becomes `AccessDays`.
- **Completion**: activities in the course completion criteria are required, others optional; a grade to pass becomes `MinimumGrade`; manual completion by a role becomes `StaffApproval` (`editingteacher` Instructor, `teacher` Assistant); no criteria means `NeverCompletes`. Cohort sync links site cohorts (`MoodleCohorts.Match`) only for an importer who may manage enrollments.
- **Restrictions**: e-mail or user name conditions become the `People` release rule, opening dates the `Date` rule; others are flagged.
- **Reported rows** fall in **Not imported from Moodle** or **Needs attention after the Moodle import** (forums, glossaries, books, wikis, unsupported question types such as embedded answers or calculated, pictures in questions, keys and quiz passwords to set, hidden items, scale grading, unmatched roles or cohorts).
- **Importing again**: `MoodleSourceRowFilter` matches earlier imports through `LearningSourceIndex` so the course and items are updated; bank questions match by source identifier.
- Not built: web services import, pictures in questions, users, enrolments and attempts, competencies and groups, question categories no quiz uses.
