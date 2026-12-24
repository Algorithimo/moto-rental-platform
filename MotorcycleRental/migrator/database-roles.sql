-- The role of the applications in the database (issue #18). Run by the migration job (run.sh) as the
-- administrator, after the migrations, connected to the database of the application. Safe to run again.
-- The role is the managed identity of the applications: it signs in with a token and has no password.
-- It reads and writes rows and nothing else: it cannot create, change or drop a table.
-- psql variables: app (the role of the applications), owner (the role that owns the tables), database.

grant connect on database :"database" to :"app";
grant usage on schema public to :"app";

-- The rest is given by the owner of the tables (issue #162), so that nothing depends on who administers.
set role :"owner";
grant select, insert, update, delete on all tables in schema public to :"app";
grant usage, select on all sequences in schema public to :"app";

-- Tables that later migrations create: they belong to the same owner.
alter default privileges for role :"owner" in schema public grant select, insert, update, delete on tables to :"app";
alter default privileges for role :"owner" in schema public grant usage, select on sequences to :"app";

-- The history of the migrations is written by the migration job only.
revoke insert, update, delete on "__EFMigrationsHistory" from :"app";
