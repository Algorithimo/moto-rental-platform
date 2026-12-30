# Result of #87: executable prototype of the screens

2026-12-29. Practice: executable prototype, used for the first time in the project, by the [plan](plan.md).

## What was done

[`docs/prototype/`](../../prototype/README.md): one page, opened by a double click, with 13 screens and 104 states of the administrator and of the driver, on fake data. A [script](evidence/check-prototype.mjs) opens every state in a browser with no window and compares it with the README of the prototype, the system use cases, the sentences of the API and the prices of the code. No code of the product changed, so no request can show anything and nothing was checked on the Compose stack. The .NET suite was not run here: the pipeline runs it on the pull request.

## Acceptance criteria

| # | Criterion | State | Proof |
|---|---|---|---|
| 1 | Every system use case with a screen can be walked through | Met for the administrator and the driver | 14 use cases of 14, 18 walks, by pressing what is on the screen ([01](evidence/01-check.txt)). SUC-19 is left out: it belongs to the operator, and its panel is chosen in #41 and #43 (D201) |
| 2 | The list of screens and states in the README matches the prototype | Met | 104 in the README, 104 in the prototype, 104 drawn, 0 differences ([01](evidence/01-check.txt)) |
| 3 | Screenshots of each screen are in `evidence/` | Met | 16 images in [screens](evidence/screens), one for each screen, and the second option of PA-92 and of PA-93; each was opened and looked at |
| 4 | The owner approved the prototype running, recorded in `docs/milestones.md` | Met in part | Approved on 2026-12-29, in the project conversation, by the images and the file to open that he was sent. Whether he opened it, and so saw it running, is not known: it is an open point below. The row is under LCA in [milestones](../../milestones.md) |

## Verification list of the plan

| Check | Result |
|---|---|
| V1, V2 | 0 differences, exit 0, in 25 seconds with the images ([01](evidence/01-check.txt)) |
| V3 | 28 deliberate breaks, the 11 of the plan and one for each other comparison, each refused and named; each copy is given only to the part of the check that should refuse it (`--only`), and the untouched folder is checked whole at the end and exits 0; 72 seconds in all ([02](evidence/02-deliberate-breaks.txt), [script](evidence/deliberate-breaks.mjs)) |
| V4 | Driver at 390 px, administrator at 1280 px, scale 2. The other 88 states were looked at too, in images that were not kept |
| V5 | The script opens the page by `file:` and follows the driver from the sign-in to the payment, 28 states; every request is to a file of the folder. Nobody opened it from the Explorer with the network off: that is left to whoever shows it to the owner |
| V6 | The same 28 states with Tab, Enter, Space and one arrow; the outline is read at each stop of the focus ([01](evidence/01-check.txt)) |
| V7, V8 | For the reviewer |
| V9 | Every checker with 0 ([03](evidence/03-checkers.txt)) |
| V10 | Only the files of the plan; the changed pages are valid UTF-8; no path of the machine in the evidence ([03](evidence/03-checkers.txt)) |
| V11 | In part: the row of the approval is in `docs/milestones.md`, with its date; that he opened the prototype is not known |
| V12 | The required checks of the pull request |

## What differs from the plan

- **The script serves the page with no port.** The plan said a local HTTP server. The antivirus of this machine writes a script of its own in each page that comes by HTTP, and that script calls its maker: the check that nothing leaves the folder failed for something that is not of the prototype. The files are now handed to the browser by its own protocol.
- **16 images and not 15.** The plan counted 13 screens and two options, and `return` has both `return-early`, the amount, and `return-done`, the other side of PA-93.
- **PA-99 is marked in two states more,** `rental-active` and `rental-completed`: they show the motorcycle too. The return and the payment show no motorcycle, only the plan and the dates. After the review it is also on `return-done` and `return-done-b`, for the days used, which only the simulation brings.
- **#36 is marked on the five states of `available` that tell the day the rental starts,** and not only on `confirm-form`: no answer of the API brings that day.
- **The line about the dates of a return is another.** The one of the plan was wrong for a driver past the expected end, who can still return today. A late return that was registered is not drawn: the README says how it looks.
- **`return-done` has a button to the payment,** besides going on by itself, because a state opened by its address stays.
- **`available-changed` does not arrive by itself** when the list is reached in a walk. The list would move under who is choosing. It is opened in the bar.
- **Who chooses in the lists of the bar stays in them.** The plan sends the focus to the title after each change; with the arrows of the keyboard that would take the person out of the list at each step.
- **Three payment states have no button.** The only state of a returned rental says "Payment confirmed", which would contradict them.
- **The script checks more:** the keyboard, the height of 44 px on the screens of the driver, the two switches, and the amounts written in the README.
- **The script has `--only <part>`,** for the deliberate breaks: a run of a part says `PARTIAL` in its output. With the whole check for each copy they took more than five minutes; now they take 69 to 75 seconds. Less than that would need more copies at the same time, and the processor is already full with three.

## What the check found

- The calendar button inside a date field had no outline when it received the focus: only the walk by keyboard showed it.
- The browser waited two seconds at most page loads, looking up the name of the fake address. It is now told to look up no name, and the whole check went from 33 to about 20 seconds without the images.
- The message about two states that draw the same named them in the order the tabs ended, so one break was sometimes not recognized. The names are now in alphabetical order.

## What the owner said

On 2026-12-29, after images of the prototype and five questions, he answered "Sim pra tudo" (yes to all):

- The prototype is approved.
- PA-92: option B, the driver does not see an identifier. Asked how the API changes, he sent the question to a survey of the code; on its facts, the platform makes the code itself and the sign-up stops asking for it, in #29.
- PA-93: option A, the platform asks for the charge when it registers the return. No issue built that request, so #320 was created.
- PA-98: English in Milestone 2, and Portuguese may come later.
- PA-99: the answer of a rental gains the model and the plate, in #36, and #24 also accepts JPEG.

After the answer, only the notes below the screens and the walk changed: a switch says which option was chosen, what is planned is not called "not decided", and every way to the sign-up leads to `signup-form-b`. The screens are as he approved them. So the other states of the sign-up, `signup-loading` in the walk among them, still show the identifier of option A, and a note says so.

## What was learned about the practice

- Drawing the refusals showed what the API does not give: the motorcycle of a rental, and a sentence that a customer understands. "The motorcycle was changed or deleted by another request. Read it again and repeat the operation" and "The photo is larger than 5242880 bytes" are correct and are not words for a driver. This belongs to PA-98.
- A state with a name is what makes the page comparable: the list, the walks and the test cases to come (#88) point to the same thing.
- The script proves that each sentence is on the screen, and not that the screen is good. That is what the owner looks at.

## Open

- Whether the owner opened the prototype and saw it running, which the fourth criterion asks. To ask with the joint approval of #84, #85, #86 and #88 (PA-90).
- The third item of PA-99, the days used of a registered return: it was not asked. Recommended, the screen keeps the ones of the simulation.
- The format of the code that the platform makes for a driver (#29).
- The script is run by command, as the ones of #84 to #86 (PA-91).
