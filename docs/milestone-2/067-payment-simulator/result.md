# Result of #67: payment provider simulator that sends signed webhooks

A sixth project, `MotorcycleRental.PaymentSimulator`, takes a charge at one address and sends one signed event to the address it was given, as [ADR 0012](../../adr/0012-payment-events-and-live-updates.md) (D208) says. It is a service of the local stack. No real money moves. The platform does not ask it for a charge (#320) nor receives its events (#68) yet. The [README](../../../README.md) says how to use it.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| A charge request results in a signed webhook delivered to the configured URL | met | `PaymentSimulatorTests.A_charge_request_results_in_a_signed_webhook_at_the_configured_address`; on Compose, against a receiver in another language that computes the signature by itself: C3 of [04-stack.txt](evidence/04-stack.txt) |
| When the receiver returns an error, the simulator retries; when it returns success, it stops | met | `EventDeliveryTests` (the seven waits and the end), `PaymentSimulatorTests.A_receiver_that_fails_gets_the_event_again_until_it_acknowledges` and the one of a receiver that takes too long; C4 of [04-stack.txt](evidence/04-stack.txt) |
| Each test switch produces the delivery it names | met | `EventDeliveryTests.Each_mode_makes_the_delivery_it_names`, `PaymentSimulatorTests.Out_of_order_the_event_of_the_second_charge_arrives_first`; C5 of [04-stack.txt](evidence/04-stack.txt) |
| Labelled as a simulator in its responses and in the documentation | met | `PaymentSimulatorTests.Every_answer_says_it_is_simulated`, `SimulatorAnswerTests`; the event says it too; README, "Simulador de pagamento" |

FT-111 is automated. FT-105 and FT-108 have only the part of the provider, and stay planned.

## The checks of the plan

| # | Proof |
|---|---|
| C1 | [01-suite.txt](evidence/01-suite.txt): 679 unit and 680 integration, 0 failures (before: 616 and 657). [02-red.txt](evidence/02-red.txt): each test red before its code, and 19 deliberate changes, each status and each mode among them, with the tests that went red |
| C2 | [03-init-env.txt](evidence/03-init-env.txt) |
| C3 to C6 | [04-stack.txt](evidence/04-stack.txt), by [stack.sh](evidence/stack.sh) |
| C7 | [05-sandbox.txt](evidence/05-sandbox.txt): from the client agent the name does not resolve and the proxy answers 403; from the main network the same request answers 401 |
| C8, C9 | [06-smoke.txt](evidence/06-smoke.txt): the whole script passes, and fails with the simulator in the network of the client agent. It ran on a copy of the stack with names and volumes of its own (the script of #28), so nothing of the machine was stopped |
| C10 | [07-checkers.txt](evidence/07-checkers.txt) |
| C11 | The path of the machine and the values of the three secrets were searched in the evidence: nothing found |

## What was not confirmed in the plan

| # | Answer |
|---|---|
| 1 | A `Program` inside a namespace is not ambiguous: the integration tests build |
| 2 | `Urls` wins over the port of the base image in both servers: 8080 and 8081 answered in the container (C3, C7) |
| 3 | Both servers hear the signal and the program ends once, with code 0, in under 10 s (C6) |
| 4 | `HttpClient.Timeout` covers the wait for the headers, but ends in a `TaskCanceledException`, not an `HttpRequestException`: test 19 was red until the code took it as "no answer" |
| 5 | A body over the limit arrives as `BadHttpRequestException` with status 413 (test 17) |
| 6 | A build of the default target does not name a stage of the simulator (06-smoke.txt) |
| 7 | Compose read the secret of the events as it is: the signature was good on the other side, which reads the same file (C3) |
| 8 | The scanner found nothing in `init-env.sh` nor in the tests. It took for a key the id of a rental in 02-red.txt (.NET writes `Key: <id>` when a dictionary refuses a repeated one) |

## What changed from the plan

- The decisions are D216 to D219: #66 took D215 while this was being written.
- The settings in seconds are also refused above one hour. The plan bounds the wait to one hour, whoever asks for it.
- More tests than the plan lists: the log carries no secret, signature or body; a stop ends a delivery with no error; a charge with a mistake stores nothing.
- `local-copy.sh` of #27 has the same two ports and image as the one of #28. The plan names only the one of #28, and both would break in the same way.
- `.gitleaks.toml`, which is not in the list of files of the plan, has one exception for that id, in that file only. Every commit is scanned, so taking the line away would not be enough.
- Test 18 was green when written, because test 7 had asked for the same code. It was seen red by a deliberate change (the delivery waited for in the request).
- #29 entered `main` in the middle, so the counts of the pages are over it.

**Outside the plan, asked for by the coordinator** after the review of pull request 325, in one commit: the row T68 says that PA-104 and PA-105 are decided; step 1 of the change of ADR 0012 says that the state of a payment can be read only after #320 and #68; the version of the system use cases names the change of SUC-18; the testing guide says that `run.sh` of the characterization also changed since its last run.

ADR 0012 was read again after its change of 2026-12-30. It is about the screens and the live channel: the contract of the simulator is the same.

## Refused by the reviewer, and corrected

The review of 725d9dc found two things. The red of both is at the end of [02-red.txt](evidence/02-red.txt).

| Found | Cause | Correction |
|---|---|---|
| In the mode `outOfOrder`, a held event that waited its 60 s with no other charge went alone and, while it was being sent again, the next charge was not held | The place was left only in the `finally`, after all the attempts. The test asked for the second charge when the first had already ended | The place is left when the wait ends. `EventDeliveryTests.A_charge_that_comes_while_the_one_that_went_alone_is_still_sent_again_is_held_too`, red before the correction |
| With redirects followed, every test stayed green, against "Anything but a 2xx is repeated" of ADR 0012 | The unit test of the 302 replaces the network with one that never follows a redirect. The code was right | `PaymentSimulatorTests.A_redirect_is_not_followed_and_the_event_is_sent_again_to_the_configured_address`, with a real server, red with `AllowAutoRedirect` changed to `true` |

`docs/business-use-cases.md`, outside the list of the plan, now names only what is missing of the payment; the coordinator allowed it.

## Known limits

Observed by the reviewer and left as they are:

- A `Retry-After` that does not fit the type of .NET is ignored, and the normal wait is used.
- A tiny `Webhook:TimeoutSeconds` stops the start with an error that does not name the setting.
- `SimulatorSettings` is a record that holds the secrets, and a record writes all its values as text: never write it to a log.
- An event already held by `outOfOrder` waits up to 60 s even when the mode goes back to `normal`.

## Not checked

- There is no public URL until Milestone 5.
- The real receiver: `Webhook__Url` points to an address of the API that #68 creates or changes.
- The 8 attempts to the end, about 12 minutes, were run with a clock of the test and not in containers.

## What was learned about the practice

Going from the pure parts to the network left the network tests with little to find, and what they found was what the fakes could not show: how the time limit of `HttpClient` ends.
