# Result of #212

The cost was real, by the rule written in the plan before measuring, and each field of a request body is now converted
once, from its last value. No answer changed.

## The numbers

Medians above the control, in each of the three rounds, on the API held to a quarter of a processor, with bodies of 65,536
bytes. Local numbers, never a result of NFR-16.

| Body | Before | After | Evidence |
|---|---|---|---|
| Repeated field, value that cannot be read | 109.2, 85.4, 65.0 ms | 0.4, 0.1, 0.1 ms | `evidence/01-before.md`, `evidence/04-after.md` |
| Repeated field, readable value | 1.6, 1.2, 1.2 ms (did not pass the rule) | 0.3, 0.1, 0.1 ms | same |
| Field name that is not text | 15.5, 15.0, 15.1 ms | 17.4, 15.6, 14.8 ms (not touched) | same |

## What was done

- `RequestBodyFormatter.Read` keeps the last value of each known field, converts it once and sets it on the request that an
  empty object gives. The second conversion, which built the request, is gone.
- Seven integration cases for the rule of the last value, seen failing with the first value made to count
  (`evidence/02-last-value-red.txt`; one case, two unreadable values, cannot be reached by that break).
- Four unit cases that count the conversions, red before the change (`evidence/03-count-red.txt`): 2, 4, 3 and 4 conversions
  of a field, as the plan had read them from the code.
- Suite: 473 unit and 404 integration pass (`evidence/05-suite.txt`). Characterization: identical to `main`
  (`evidence/06-characterization.txt`).

## What differs from the plan

- The plan says #207 and #208 enter first. #208 was in `main`; #207 had not entered, and the work went on without it. Both
  measurements are of the same code but for this change.
- The characterization ran against a PostgreSQL and a RabbitMQ container made for it, not the development ones, because the
  script drops the database it runs on and that one holds data.
- The roadmap: as with #209 and #210, the issue is marked closed (`SNAPSHOT.closed` of `roadmap.html`, "done" in
  `roadmap-andamento.md`) with the check at the public URL, after the deploy. `roadmap-andamento.md` says "in progress" here.

## What was open in the plan, now confirmed

- `JsonPropertyInfo.Set` sets the properties of the positional records, `null` included (the suite sends them).
- The API starts and answers the 400 of the measurement with `Host=unused` as its connection string.

## Still to do after the deploy

At the public URL: a motorcycle with `year` 2024 then `"abc"` and no `plate` is answered 400 with `year` and `plate`, and
nothing is stored.

## Risk register

Compared with RK-01 and RK-27: nothing changes. No limit and no rule of who may call was touched, and the cost removed was
not one of the measured endpoints missing the target of NFR-16.

## Proposed issue, not created

The names that are not text pass the same 10 ms against the control, so the plan asks for a new issue to be proposed.

**Title:** A field name that is not text costs an exception each time it is sent

**Why:** `NameOf` in `RequestBodyFormatter.cs` learns that a name is not text (`"\ud800"`) from an exception, once for each
field sent. A body of 65,536 bytes of such names took 15.5, 15.0 and 15.1 ms more than the same size of other unknown names,
in the median of three rounds, on a quarter of a processor (`docs/issues/212-one-conversion/evidence/01-before.md`, measured
again in `04-after.md`: 17.4, 15.6 and 14.8 ms). The 95th percentile reached 184 ms in one round.

**What to do:** test first that such a name is still ignored (a test exists in `RequestMistakeTests`); then find out that a
name is not text without an exception, or stop looking after the first ones, and measure again with `measure.mjs`.

**Acceptance criteria:**

- [ ] The body of names that are not text is less than 10 ms above the control in each of three rounds.
- [ ] Every answer stays the same, and the characterization is identical.
