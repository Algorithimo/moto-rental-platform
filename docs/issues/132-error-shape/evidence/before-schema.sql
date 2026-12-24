SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;
SET default_tablespace = '';
SET default_table_access_method = heap;
CREATE TABLE public."Drivers" (
    "Id" uuid NOT NULL,
    "Identifier" character varying(50) NOT NULL,
    "Name" character varying(200) NOT NULL,
    "CNPJ" character varying(14) NOT NULL,
    "BirthDate" date NOT NULL,
    "CNHNumber" character varying(11) NOT NULL,
    "CNHType" character varying(2) NOT NULL,
    "CNHImageUrl" character varying(500),
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL
);
ALTER TABLE public."Drivers" OWNER TO postgres;
CREATE TABLE public."MotorcycleEvents" (
    "Id" uuid NOT NULL,
    "MotorcycleId" uuid NOT NULL,
    "EventType" character varying(50) NOT NULL,
    "Year" integer NOT NULL,
    "EventData" jsonb NOT NULL,
    "ProcessedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "SourceEventId" uuid
);
ALTER TABLE public."MotorcycleEvents" OWNER TO postgres;
CREATE TABLE public."Motorcycles" (
    "Id" uuid NOT NULL,
    "Identifier" character varying(50) NOT NULL,
    "Year" integer NOT NULL,
    "Model" character varying(100) NOT NULL,
    "Plate" character varying(10) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL
);
ALTER TABLE public."Motorcycles" OWNER TO postgres;
CREATE TABLE public."Rentals" (
    "Id" uuid NOT NULL,
    "MotorcycleId" uuid NOT NULL,
    "DriverId" uuid NOT NULL,
    "Plan" text NOT NULL,
    "StartDate" date NOT NULL,
    "EndDate" date NOT NULL,
    "ExpectedEndDate" date NOT NULL,
    "DailyRate" numeric(10,2) NOT NULL,
    "TotalAmount" numeric(10,2) NOT NULL,
    "Status" character varying(20) NOT NULL,
    "ReturnDate" date,
    "PenaltyAmount" numeric(10,2),
    "AdditionalAmount" numeric(10,2),
    "FinalAmount" numeric(10,2),
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL
);
ALTER TABLE public."Rentals" OWNER TO postgres;
CREATE TABLE public."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL
);
ALTER TABLE public."__EFMigrationsHistory" OWNER TO postgres;
ALTER TABLE ONLY public."Drivers"
    ADD CONSTRAINT "PK_Drivers" PRIMARY KEY ("Id");
ALTER TABLE ONLY public."MotorcycleEvents"
    ADD CONSTRAINT "PK_MotorcycleEvents" PRIMARY KEY ("Id");
ALTER TABLE ONLY public."Motorcycles"
    ADD CONSTRAINT "PK_Motorcycles" PRIMARY KEY ("Id");
ALTER TABLE ONLY public."Rentals"
    ADD CONSTRAINT "PK_Rentals" PRIMARY KEY ("Id");
ALTER TABLE ONLY public."__EFMigrationsHistory"
    ADD CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId");
CREATE UNIQUE INDEX "IX_Drivers_CNH" ON public."Drivers" USING btree ("CNHNumber");
CREATE UNIQUE INDEX "IX_Drivers_CNPJ" ON public."Drivers" USING btree ("CNPJ");
CREATE UNIQUE INDEX "IX_Drivers_Identifier" ON public."Drivers" USING btree ("Identifier");
CREATE INDEX "IX_MotorcycleEvents_ProcessedAt" ON public."MotorcycleEvents" USING btree ("ProcessedAt");
CREATE INDEX "IX_MotorcycleEvents_Year" ON public."MotorcycleEvents" USING btree ("Year");
CREATE INDEX "IX_MotorcycleEvents_Year_ProcessedAt" ON public."MotorcycleEvents" USING btree ("Year", "ProcessedAt");
CREATE INDEX "IX_Motorcycles_Identifier" ON public."Motorcycles" USING btree ("Identifier");
CREATE UNIQUE INDEX "IX_Motorcycles_Plate" ON public."Motorcycles" USING btree ("Plate");
CREATE INDEX "IX_Rentals_DriverId_Status" ON public."Rentals" USING btree ("DriverId", "Status");
CREATE INDEX "IX_Rentals_MotorcycleId_Status" ON public."Rentals" USING btree ("MotorcycleId", "Status");
CREATE INDEX "IX_Rentals_Status" ON public."Rentals" USING btree ("Status");
CREATE UNIQUE INDEX "UX_MotorcycleEvents_SourceEventId" ON public."MotorcycleEvents" USING btree ("SourceEventId");
CREATE UNIQUE INDEX "UX_Rentals_ActiveDriver" ON public."Rentals" USING btree ("DriverId") WHERE (("Status")::text = 'Active'::text);
CREATE UNIQUE INDEX "UX_Rentals_ActiveMotorcycle" ON public."Rentals" USING btree ("MotorcycleId") WHERE (("Status")::text = 'Active'::text);
ALTER TABLE ONLY public."Rentals"
    ADD CONSTRAINT "FK_Rentals_Drivers_DriverId" FOREIGN KEY ("DriverId") REFERENCES public."Drivers"("Id") ON DELETE RESTRICT;
ALTER TABLE ONLY public."Rentals"
    ADD CONSTRAINT "FK_Rentals_Motorcycles_MotorcycleId" FOREIGN KEY ("MotorcycleId") REFERENCES public."Motorcycles"("Id") ON DELETE RESTRICT;
