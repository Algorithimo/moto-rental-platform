-- psql -v n=<motorcycles> : 40% of them with an active rental, three finished rentals for each one.
-- Only for a database made for the measurement: it goes around the rules of the application.
INSERT INTO "Motorcycles" ("Id","Identifier","Year","Model","Plate","CreatedAt","UpdatedAt")
SELECT gen_random_uuid(), 'M-'||i, 2020 + i % 7,
  (ARRAY['Sport 110i','CG 160 Start','CG 160 Titan','Factor 150','Biz 125','Pop 110i','Fazer 250','NMax 160'])[1 + i % 8],
  chr(65 + (p/17576000%26)::int)||chr(65 + (p/676000%26)::int)||chr(65 + (p/26000%26)::int)||(p/2600%10)||chr(65 + (p/100%26)::int)||lpad((p%100)::text,2,'0'),
  now(), now()
FROM (SELECT i, i::bigint * 104729 % 456976000 AS p FROM generate_series(1, :n) i) s;
INSERT INTO "Drivers" ("Id","Identifier","Name","CNPJ","BirthDate","CNHNumber","CNHType","CreatedAt","UpdatedAt")
SELECT gen_random_uuid(), 'D-'||i, 'Driver '||i, lpad(i::text,14,'0'), '1990-05-15', lpad(i::text,11,'0'), 'A', now(), now()
FROM generate_series(1, greatest(:n / 2, 1)) i;
CREATE TEMP TABLE m AS SELECT "Id" id, row_number() OVER (ORDER BY random()) k FROM "Motorcycles";
CREATE TEMP TABLE d AS SELECT "Id" id, row_number() OVER () k FROM "Drivers";
CREATE UNIQUE INDEX ON d (k);
ANALYZE m; ANALYZE d;
INSERT INTO "Rentals" ("Id","MotorcycleId","DriverId","Plan","StartDate","EndDate","ExpectedEndDate","DailyRate","TotalAmount","Status","CreatedAt","UpdatedAt")
SELECT gen_random_uuid(), m.id, d.id, 'Days7', current_date, current_date + 7, current_date + 7, 30, 210, 'Active', now(), now()
FROM m JOIN d USING (k) WHERE m.k <= :n * 0.4;
INSERT INTO "Rentals" ("Id","MotorcycleId","DriverId","Plan","StartDate","EndDate","ExpectedEndDate","DailyRate","TotalAmount","Status","ReturnDate","FinalAmount","CreatedAt","UpdatedAt")
SELECT gen_random_uuid(), m.id, d.id, 'Days7', current_date - 30*r, current_date - 30*r + 7, current_date - 30*r + 7, 30, 210, 'Completed', current_date - 30*r + 7, 210, now(), now()
FROM generate_series(1,3) r CROSS JOIN m JOIN d ON d.k = 1 + (m.k * r) % (SELECT count(*) FROM d);
VACUUM ANALYZE;
SELECT (SELECT count(*) FROM "Motorcycles") motorcycles, (SELECT count(*) FROM "Rentals") rentals,
  (SELECT count(*) FROM "Rentals" WHERE "Status"='Active') active, pg_size_pretty(pg_database_size(current_database())) size;
