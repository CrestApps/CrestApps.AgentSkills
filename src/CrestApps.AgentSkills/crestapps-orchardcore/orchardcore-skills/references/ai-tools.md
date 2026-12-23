# AI tools and agents

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

The **Skills agent** (`skills-agent`) carries them all.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `deleteCertificate` | Deletes a certificate record. | Destructive | `AssignSkills`, for people the caller may manage |
| `deleteCertificationType` | Deletes a certification type; the certificates of this type are kept. | Destructive | `ManageSkills` |
| `deleteSkill` | Deletes a skill from the catalog; nobody holds it any more afterwards. | Destructive | `ManageSkills` |
| `findSkillHolders` | Finds the people who hold a skill at or above a proficiency on a date. | Read | `ViewSkills` |
| `getSubjectSkills` | Returns the skills a person holds (proficiency, effective dates and whether each counts today) and their certificates, for a user or a staff member. | Read | `ViewSkills` |
| `listCertificates` | Lists the certificates people hold, filtered by person, certification type, status or expiring within a number of days, with paging. | Read | `ViewSkills` |
| `listSkills` | Lists the skill catalog, or the certification types with `kind` `certificationType`. | Read | `ViewSkills` |
| `saveCertificate` | Records a certificate for a user or staff member, or updates one: certification type, number, issued and expiry dates and notes. | Write | `AssignSkills`, for people the caller may manage |
| `saveCertificationType` | Creates or updates a certification type: name, issuer, validity in months, reminder days before expiry, document required and enabled. | Write | `ManageSkills` |
| `saveSkill` | Creates or updates a skill in the catalog: name, category, description, the certification it requires and enabled. | Write | `ManageSkills` |
| `saveSkillAssignment` | Gives a user or staff member a skill, changes its proficiency (1 to 5) and effective dates, or with `remove` takes the skill away (a skill held through a linked user or staff record is removed there). | Write | `AssignSkills`, for people the caller may manage |
| `setCertificateStatus` | Verifies a pending certificate, rejects a pending one with a reason its holder is told, or revokes one with a reason. | Write | `AssignSkills`, for people the caller may manage |

A person is named by `subjectKind` (`User` or `Staff`) and `subjectId` (a user id, user name or email, or a staff member id). A tool can't attach the copy of a certificate, so one whose certification needs it stays pending until someone attaches it.
