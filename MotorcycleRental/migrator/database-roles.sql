-- The role of the applications in the database (issue #18). Run by the migration job (run.sh) as the
-- administrator, after the migrations, connected to the database of the application. Safe to run again.
-- The role is the managed identity of the applications: it signs in with a token and has no password.
-- It reads and writes rows and nothing else: it cannot create, change or drop a table.
-- psql variables: app_role, database.

grant connect on database :"database" to :"app_role";
grant usage on schema public to :"app_role";
grant select, insert, update, delete on all tables in schema public to :"app_role";
grant usage, select on all sequences in schema public to :"app_role";

-- Tables that later migrations create (they are created by the role that runs this file).
alter default privileges in schema public grant select, insert, update, delete on tables to :"app_role";
alter default privileges in schema public grant usage, select on sequences to :"app_role";

-- The history of the migrations is written by the pipeline only.
revoke insert, update, delete on "__EFMigrationsHistory" from :"app_role";
