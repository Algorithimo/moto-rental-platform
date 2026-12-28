# Issue #212: convert each field of a request body once

Approach: tdd

No scenarios: every answer stays the same, and what changes is the work done to reach it.

## Practice

TDD, measurement first, as in #192. No code changes before the numbers of step 1 pass the rule written below. If they do
not, the issue closes with the numbers.

### How it is today

`MotorcycleRental/src/MotorcycleRental.Api/Requests/RequestBodyFormatter.cs`:

- `Read` calls `CanRead` for every known field sent, repetitions included. `CanRead` converts the value and throws the
  result away; a value that cannot be read costs at least one exception.
- `Read` then writes the readable values to JSON again and converts them all a second time to build the request. So **a
  field sent once is also converted twice**, which the issue does not say.
- The last value of a repeated field counts, by a comment in the code; no test was found for it.
- A body has 64 KB at most (`LimitSettings.cs`), about 6,500 fields of 10 bytes, and an address has 100 requests a minute.

### Choices made here

| Question | Choice | Reason |
|---|---|---|
| Is a count enough as the test? | Yes, for the suite. The time is measured by a script and never asserted | A count is the same on every machine |
| What does "converted at most once" include? | The conversion that builds the request too | It is what the criterion and the title say. Dropping only the repetitions would leave two |
| #207 and #208 | They enter first: update the branch from `main` before step 1, so both measurements differ only by this change | Nothing of them is done here |

## Step 1: the measurement

`docs/issues/212-one-conversion/measure.mjs`, a script with no package, sends the bodies below to
`POST /api/admin/motorcycles` and reads the time of the server from `Server-Timing` (ADR 0010). Each body has exactly
65,536 bytes, the largest accepted, padded by one unknown text field `note`. Each has a valid `identifier`, `model` and, as its
last `year`, 2024, and **no `plate`**: all are answered 400 with "Plate is required" alone, so nothing reads the database
and all take the same path. The script stops if an answer is another one.

| Body | What fills it | What it tells |
|---|---|---|
| Ordinary | `note` alone | The base the issue asks for |
| Control | `"yeap":10,` repeated: a name that is no field, so nothing is converted | The cost of reading many fields, which this change does not remove |
| Repeated, readable | `"year":10,` repeated | The conversions |
| Repeated, unreadable | `"year":"",` repeated | The conversions and their exceptions |
| Names that are not text | `"\ud800":1,` repeated | Information only: see "Decisions for the owner" |

The API runs in its image with the size of the published one, a quarter of a processor and 0.5 GiB. From the root of the
repository (in Git Bash):

```bash
docker build -t moto-rental-api:212-before MotorcycleRental
docker run -d --rm --name api-212 --cpus 0.25 --memory 512m -p 127.0.0.1:8212:8080 \
  -e RateLimit__PermitsPerMinute=0 -e "ConnectionStrings__DefaultConnection=Host=unused" moto-rental-api:212-before
node docs/issues/212-one-conversion/measure.mjs http://127.0.0.1:8212
docker stop api-212
```

100 requests of each body to warm up, not counted. Then three rounds of 30 requests of each body, the bodies in turn, one request
at a time with 200 ms between them. The report gives the median and the 95th percentile by body and round, and the differences of
the medians.

### Which difference counts as real (written before measuring)

**Real:** for at least one of the two repeated bodies, in **each** of the three rounds, its median is **10 ms or more**
above the median of the ordinary body **and** 10 ms or more above the median of the control.

- Why 10 ms: it is a tenth of the 100 ms of NFR-16. One address within its limit would also spend with it one second of
  the 15 seconds of processor the published API has in a minute.
- Why the control too: a difference that the control also shows comes from reading many fields, and stays after the change.
- If the rule passes in one or two rounds only, the run is repeated once with 100 requests of each body in a round, and that run
  decides: all three rounds, or not real.

These are local numbers, never a result of NFR-16. `evidence/01-before.md` holds the command, the commit, the numbers, the
rule and its outcome, and the machine as processor model, memory, operating system and Docker version, with no name of user, machine
or folder.

### If the cost is not real

Steps 2 to 4 are not done and nothing under `MotorcycleRental/` changes, tests included. The pull request holds this plan, the script,
the evidence, `result.md` (with the numbers, and that the rule of the last value still has no test) and the roadmap
pages. It says `Closes #212`.

## Alternatives considered

| Alternative | Why not |
|---|---|
| A test that asserts a time | It depends on the machine and fails for no reason of the code |
| BenchmarkDotNet over the formatter | A new package, and it measures a whole processor, not the request on a quarter of one |
| Skip the repetitions, keep the check and then the build | The smallest diff, but each readable field is still converted twice: the criterion is not met |
| Convert the whole request at once, and field by field only when that fails | One conversion for a good body, more for a body with a mistake: the criterion is not met |
| Refuse a repeated field | Out of scope: it changes an answer of today |

## Test plan (TDD)

Only when step 1 says the cost is real.

### Step 2: the last value counts (green on the code of today)

Integration, in `RequestMistakeTests`, through `POST /api/admin/motorcycles` against PostgreSQL in its container; the refusals are read
through `Support/Refusals.cs`.

| # | Test | Sent | Expected |
|---|---|---|---|
| 1 | `Of_a_field_sent_twice_the_last_value_is_stored` | `year` 2020, then 2024; and `year` `"abc"`, then 2024 | 201; the row has 2024 |
| 2 | `Of_a_field_sent_twice_an_unreadable_last_value_is_refused` | `year` 2024, then `"abc"`; and `"abc"`, then `"def"` | 400, `year` "Must be a whole number", once; no row |
| 3 | `Of_a_field_sent_twice_an_empty_last_value_is_missing` | `year` 2024, then `null` | 400, `year` "Year is required"; no row |
| 4 | `A_field_sent_again_in_another_case_is_the_same_field` | `year` 2020, then `YEAR` 2024 | 201; the row has 2024 |
| 5 | `The_mistakes_of_a_body_with_repeated_fields_are_all_told` | no `model`, `year` 2024 then `"abc"`, `plate` `"ABC1D23"` then `"1"` | 400 with three fields: `model` required, `year` format, `plate` format |

They start green, so each is shown failing by making the first value count on purpose (`evidence/02-last-value-red.txt`),
and the break is undone.

### Step 3: the count (red, then green)

Unit, new class `RequestBodyFormatterTests` in `MotorcycleRental.UnitTests/Api`. It calls the public `ReadRequestBodyAsync` for a
`CreateMotorcycleRequest` with a `DefaultHttpContext`, no validator registered, and two test converters (`string` and `int`)
that note each value they are asked to read and then read it as usual. No database, broker or clock.

`Each_field_is_converted_once_and_only_its_last_value`, a theory over the four fields. In each case the values noted must be
exactly the last ones, each once:

| Case | Conversions of the field today |
|---|---|
| Each field sent once | 2 |
| Each field sent three times, all readable | 4 |
| `year` sent three times, the last one unreadable | 3 |
| `year` sent three times, only the last one readable | 4 |

The numbers of today are read from the code; the red run confirms or corrects them (`evidence/03-count-red.txt`).

### Step 4: the change

In `RequestBodyFormatter.Read` only:

1. Go through the fields sent and keep, for each known field, its last value. Nothing is converted here.
2. Convert each kept value once. A readable one is set on the request; an unreadable one is reported with `AcceptedFormat`.
   `CanRead` becomes the conversion that returns the value; its rule about the names of an enumeration stays.
3. The request starts as the one an empty object gives (`{}`), and each value is set through the description of the field that the
   code already uses (`JsonPropertyInfo`). The second conversion goes away.

Untouched: the reading of the JSON, the validator, the rule that an unreadable field is not also called missing, the sentences and the request
classes. The change adds no lock, wait, retry or cache, so there is no failure of a mechanism to describe.

The red test and the change go in one commit, so that no commit leaves the suite red.

### Step 5: checks

| Check | Expected | Evidence |
|---|---|---|
| The commands of step 1 with the image `moto-rental-api:212-after`, on the same machine | Both repeated bodies less than 10 ms above the control in each round. If not, the cause is found before merging | `evidence/04-after.md`, with the numbers of `01` next to its own |
| `dotnet test MotorcycleRental/MotorcycleRental.sln` | All pass, `RequestMistakeTests` with no line of an existing test changed | `evidence/05-suite.txt` |
| Build, then `bash docs/issues/004-dotnet10/run.sh net10.0 <name>` on `main` and on the branch, and `diff` | Identical | `evidence/06-characterization.txt` |
| Search the evidence for local paths (`grep -rn "Users"`) | None | |
| After the deploy, at the public URL: a motorcycle with `year` 2024 then `"abc"` and no `plate` | 400 with `year` and `plate`; nothing stored | `result.md` |

Pages in the same pull request: the pattern "A mistake in a request is told by field" of `CLAUDE.md` gains "of a field sent more than once
the last value counts, and each field is converted once"; the counts of tests in "Commands"; the roadmap pages; and the
outcome is compared with RK-01 and RK-27 of the risk register.

## Decisions for the owner

**A field name that is not text (`"\ud800"`) also costs an exception each time** (`NameOf`), and this change does not remove it: it is
a name, not the conversion of a known field, so no criterion covers it. Options:

1. **Measure it here and leave the code (recommended, and planned).** If it passes the same 10 ms against the control, a new
   issue is proposed with the number.
2. Remove it here too. The issue grows by a case it does not name.

## Not confirmed

- That `JsonPropertyInfo.Set` exists and works for the properties of a positional record (`init`), in the version of
  `System.Text.Json` of .NET 10, with a nullable value (`int?`, `DateTime?`, `Guid?`, an enumeration). If it does not, the
  request is built by calling the constructor of the record with the converted values by name; the tests are the same.
- That the API starts and answers this 400 with `Host=unused` as its connection string. The code opens no connection on this
  path, as read; it was not run. If it does not, the container gets a throwaway PostgreSQL.
