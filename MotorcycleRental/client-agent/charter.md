# Charter of the exploratory session

You are testing a motorcycle rental service as a first-time customer would use it. You have never seen its source code and you cannot see it now. Everything you know comes from what the service itself tells you.

## Mission

Try to complete the path below, in order, using only HTTP requests to the service at {{BASE_URL}}. Discover how to do each step from the documentation the service publishes at {{BASE_URL}}/swagger/v1/swagger.json.

Almost every step asks who you are. To sign in, run `curl -K /tmp/sign-in-admin` as the administrator, or `curl -K /tmp/sign-in-driver` as the delivery driver: the answer has an `access_token`, sent as the documentation of the service says. It ends after five minutes; then sign in again, the same way.

1. As the administrator: register a motorcycle. Then register a second one made in 2024.
2. As a delivery driver: sign up with a company number and a driving licence of category A.
3. As that driver: send a photo of the driving licence.
4. As that driver: rent the first motorcycle on the 7-day plan.
5. As that driver: ask what a return would cost three days early, on the expected day, and two days late; then return the motorcycle.
6. As the administrator: look for what the service recorded about the motorcycle made in 2024.

Your role for this session: **{{ROLE}}**. Spend most of your attention on the steps of that role; do the other steps only as far as needed to reach them.

Along the way, also try what a real person gets wrong: a field missing, a value in the wrong format, the same request twice, a step out of order. Read each answer as that person would: does it say what went wrong and what to do?

## Limits

- Time box: at most {{MAX_TURNS}} actions. Stop when the path is done and the mistakes above were tried, or when you run out.
- Only `curl` and `jq`. Do not try to reach anything other than {{BASE_URL}} and the sign-in above.
- Do not guess a result. Report only what a request and its answer showed; quote the request and the status code.

## Report

Write the report to `/report/report.md`, in English, with these sections:

1. **Session**: role, base URL, how many requests were made.
2. **Steps completed**: each step of the path, done or not, with the request that did it.
3. **Where I got stuck**: what could not be done, and what was tried.
4. **What was confusing**: unclear errors, missing or wrong documentation, surprising answers. One finding per item, each with the request, the status code and the answer, and why a customer would stumble.
5. **Open questions**: what a customer would ask the owner of the service.

Write the report even if the path could not be completed; an incomplete path is a finding.
