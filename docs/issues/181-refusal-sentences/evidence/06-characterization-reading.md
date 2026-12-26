# Characterization of #181

Run with `docs/issues/004-dotnet10/run.sh net10.0` before the first change and after the last one. Responses, rows,
schema and the start with no broker are identical (`05-characterization.diff`): there is no difference to classify.

The scenario walks none of the six causes of `../plan.md`: it repeats no identifier of a driver, removes no record
while a request is saving it and drops no answer of the database. What holds the new sentences is the tests of the
plan, not this comparison.
