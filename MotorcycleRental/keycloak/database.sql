-- The role and the database of Keycloak, in the database server of the stack. Safe to run again; reads no table of the platform.
-- Run by the service "keycloak-db" of docker-compose.yml.

-- A statement that fails is written in the log of the server: not the one that carries the password.
set log_min_error_statement = panic;

\getenv pw KEYCLOAK_DB_PASSWORD
select 'create role keycloak login' where not exists (select from pg_roles where rolname = 'keycloak') \gexec
alter role keycloak password :'pw';

-- template0: a session open on template1 would block the creation.
select 'create database keycloak owner keycloak template template0'
  where not exists (select from pg_database where datname = 'keycloak') \gexec
