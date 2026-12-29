# 0002. Azure services and monthly cost

- Status: accepted
- Date: 2026-12-22
- Decided by: the repository owner (the options were shown with prices and what was not confirmed; the recommended combination was chosen on 2026-12-22)
- Issue: #12

Every page below was read on 2026-12-22. Every price is the retail price of the [Azure Retail Prices API](https://learn.microsoft.com/en-us/rest/api/cost-management/retail-prices/azure-retail-prices) read on the same day, in US dollars, kept in [the evidence of the issue](../milestone-1/012-adr-azure/evidence/01-retail-prices.txt). A month is counted as 730 hours. The pricing pages did not show their figures to the tool that read them, so no price here comes from a page.

## Context and problem

The API and the worker run in containers, with PostgreSQL, a broker and files on local disk. They must be published on Azure at a cost the owner can bound (NFR-02): a budget alert, scale to zero where the service has it, one command that removes everything. The premise is a new Azure free account. Which service answers each need, in which region, and what does a month cost while the free allowances last and after they end?

## Decision drivers

- Cost first: nothing that charges by the hour while nobody uses it, when an alternative exists.
- The API wakes on HTTP and the worker on messages (NFR-08).
- The same images that run in Compose.
- What a reader of the repository expects to see: managed database, managed broker, deployment from GitHub Actions with no stored key.

## What the free account gives

- A credit of 200 dollars for 30 days; the card is not charged, and the account must be moved to pay-as-you-go to go on after the 30 days or the credit ([free account](https://azure.microsoft.com/en-us/pricing/purchase-options/azure-account)). The services free for 12 months continue only after that move ([free services](https://azure.microsoft.com/en-us/pricing/free-services/)).
- Free for 12 months: PostgreSQL flexible server, 750 hours of B1MS with 32 GB of storage and 32 GB of backup; one Standard container registry with 100 GB ([free account](https://azure.microsoft.com/en-us/pricing/purchase-options/azure-account)).
- Always free: Container Apps, 180,000 vCPU-seconds, 360,000 GiB-seconds and 2 million requests per subscription per month ([pricing](https://azure.microsoft.com/en-us/pricing/details/container-apps/), [billing](https://learn.microsoft.com/en-us/azure/container-apps/billing)).
- Not found on the pages read: a free allowance for Service Bus and for Blob storage.

## Options considered

### Hosting of the API and the worker

| | Azure Container Apps, Consumption | Azure App Service on Linux |
|---|---|---|
| Scale to zero | Yes: "no usage charges apply when an application is scaled to zero" ([pricing](https://azure.microsoft.com/en-us/pricing/details/container-apps/)) | Not offered by the plan; B1 is charged by the hour |
| The worker, with no HTTP | A scale rule on the length of a Service Bus queue, with managed identity, set by CLI or template and not by the portal ([scaling](https://learn.microsoft.com/en-us/azure/container-apps/scale-app)) | A second always-on app |
| Price | Free inside the monthly grant; after it, 0.000024 per vCPU-second and 0.000003 per GiB-second while active, 0.40 per million requests | F1: free, 60 CPU minutes a day, "not supported" for production, containers on it not found ([pricing](https://azure.microsoft.com/en-us/pricing/details/app-service/linux/)). B1: 0.017 an hour, 12.41 a month, for each plan |
| Cost of the environment | None for a Consumption-only environment ([environments](https://learn.microsoft.com/en-us/azure/container-apps/environment)) | The plan itself |

### Messaging

| | Service Bus Basic | Service Bus Standard |
|---|---|---|
| Queues | Yes | Yes |
| Topics and subscriptions, sessions, duplicate detection | No | Yes |
| Scheduled messages | Yes | Yes |
| Price | 0.05 per million operations, no base charge | 10.00 a month of base charge, 13 million operations included |

Source of the features: [Service Bus pricing](https://azure.microsoft.com/en-us/pricing/details/service-bus/). Dead-letter queues on Basic were not found on the pages read.

### Region

| | East US 2 | Brazil South |
|---|---|---|
| PostgreSQL B1MS | 0.017 an hour, 12.41 a month | 0.035 an hour, 25.55 a month |
| PostgreSQL storage | 0.115 per GB a month | 0.2185 per GB a month |
| Container Apps, Service Bus, registry | Same price in both | Same price in both |
| Distance to the users of the demonstration | Farther | Nearer |

### Redis (used from Milestone 2)

| | Azure Managed Redis B0 | Azure Cache for Redis Basic C0 | Redis as a container in the same environment |
|---|---|---|---|
| State of the product | Current | To be retired on 2028-09-30 ([retirement](https://learn.microsoft.com/en-us/azure/azure-cache-for-redis/retirement-faq)) | A container, not a managed service |
| Price | 0.016 an hour, 11.68 a month | 0.022 an hour, 16.06 a month | The consumption of one replica that never stops |
| Scale to zero | Not found ([pricing](https://azure.microsoft.com/en-us/pricing/details/managed-redis/)) | No | No |

## Decision

| Need | Service | Why |
|---|---|---|
| Region | East US 2 | Half the price of the database; the target of 100 ms is time on the server (NFR-16), which the distance does not change |
| API and worker | Azure Container Apps, one Consumption-only environment, two apps | Scale to zero for both, inside an always-free grant |
| Database | Azure Database for PostgreSQL flexible server, B1MS, 32 GB | Free for 12 months; the smallest burstable size (1 vCore, 2 GiB, [pricing](https://azure.microsoft.com/en-us/pricing/details/postgresql/flexible-server/)) |
| Messaging | Service Bus **Basic**, one queue | One event and one consumer: a queue is enough, and Basic has no base charge. Topics would cost 10.00 a month for nothing the product uses |
| Files | Blob storage, general purpose v2, Hot, LRS | Charged by what is stored: 0.0184 per GB a month ([pricing](https://azure.microsoft.com/en-us/pricing/details/storage/blobs/)) |
| Images | Azure Container Registry, the Standard registry of the free account; Basic after the 12 months | Pulled by the apps with a managed identity, no password ([containers](https://learn.microsoft.com/en-us/azure/container-apps/containers)) |
| Logs and traces | Azure Monitor: one Log Analytics workspace and Application Insights on it | The first 5 GB a month are free; 31 days of retention with no charge ([pricing](https://azure.microsoft.com/en-us/pricing/details/monitor/)) |
| Redis | Azure Managed Redis B0, created only when #40 starts | The current product; the other is being retired. Reread the price in #40 |
| Bound on the cost | A budget on the resource group with e-mail alerts (#13) | It only notifies: "resources aren't affected, and your consumption isn't stopped", and the costs take 8 to 24 hours to appear ([budgets](https://learn.microsoft.com/en-us/azure/cost-management-billing/costs/tutorial-acm-create-budgets)). The command that removes everything is the real brake |

## Monthly estimate

For the demonstration: a few hundred requests a day, less than 1 GB of photos, less than 5 GB of logs, both apps at zero replicas when idle.

| Item | During the 12 free months | After them |
|---|---|---|
| Container Apps (API and worker) | 0.00 (inside the grant) | 0.00 (the grant is always free) |
| PostgreSQL B1MS, 730 hours | 0.00 (750 hours free) | 12.41 |
| PostgreSQL storage, 32 GB | 0.00 | 3.68 |
| Service Bus Basic, under 1 million operations | 0.05 at most | 0.05 at most |
| Blob storage, under 1 GB, and its operations | under 0.10 | under 0.10 |
| Container registry | 0.00 (Standard free) | 5.00 (Basic, 0.1666 a day for 30 days) |
| Log Analytics, under 5 GB | 0.00 | 0.00 |
| **Total without Redis** | **under 0.20** | **about 21.20** |
| Redis B0, from #40 on, while it exists | 11.68 | 11.68 |

In Brazil South the same table ends at about 37.70 after the free months (database 25.55, storage 6.99).

What scales to zero: the API and the worker. What charges by the hour whatever the use: the database (after the free months), the registry (after them) and Redis. What happens when the free period ends: nothing stops; the database and the registry start to be charged, about 21 dollars a month, unless the teardown command of #13 was run. In the first 30 days the 200 dollars of credit cover any mistake; after the move to pay-as-you-go there is no ceiling, only the alert.

### Consequences

- Good: the published environment costs cents a month for a year, and the two processes cost nothing while idle.
- Good: nothing is specific to one host: the same two images, settings by environment variables.
- Bad: with one queue and no topics, a second consumer of the same event would need Standard (10.00 a month) or a second queue. The handler of #21 does not change in either case.
- Bad: the first request after idle waits for a container to start (RK-27, measured apart in #138), and the worker takes the polling interval of the scale rule to wake (RK-19).
- Bad: East US 2 is farther from Brazil; what a user sees includes that distance.
- Bad: the budget does not stop spending.

## What was not confirmed

1. **A new meter of Container Apps.** The price list has "Environment Management Hour" and "Environment Planned Maintenance Hour" at 0.10 an hour, effective 2026-09-01; at 730 hours that would be 73.00 a month. The pages read do not name these meters; they say a Consumption-only environment has no cost and that a management charge applies to the Dedicated plan, private endpoints and planned maintenance. Read as: it does not apply to this design. To confirm in #13 and #16: create the environment as Consumption-only, with no private endpoint and no planned maintenance window, and read the cost analysis after two days. Note of #16 (2026-12-22): the type "Consumption only" is now called legacy; the environment was created with workload profiles and the Consumption profile alone, for which the billing page says no plan management charge applies. The cost analysis is to be read from 2026-12-24 on.
2. **Stopping the database.** The pricing page says the flexible server has stop and start; for how long it stays stopped and what is charged meanwhile was not found (the page of the documentation answered 404). The estimate assumes it runs all month.
3. **Dead-letter queue on Service Bus Basic**: not found on the pages read. To confirm in #23 before the transport is written; if Basic lacks it, the choice between Standard and a second queue comes back to the owner.
4. **Free allowance of Application Insights**: not found apart from the 5 GB of the workspace.
5. A public registry outside Azure would cost nothing in Azure, and Container Apps accepts "any public or private container registry" ([containers](https://learn.microsoft.com/en-us/azure/container-apps/containers)); its own terms were not read, so it is not an option of this record.

## Change of 2026-12-23: the region is North Central US

Decided by the repository owner on 2026-12-23, in #18. The free trial subscription cannot create a PostgreSQL flexible server in East US 2: the service answers "Subscriptions are restricted from provisioning in this region" ([evidence](../milestone-1/018-managed-postgres/evidence/01-region.txt)). The options shown were to move everything to a region that is not restricted, to put only the database elsewhere, or to ask support for an exception. The owner chose to move everything to North Central US: the price list has the same prices there for the database (0.017 an hour), Container Apps, the registry, Service Bus Basic and Managed Redis B0; blob storage is 0.0208 instead of 0.0184 per GB a month. The estimate above stands. Brazil South was offered again and declined for its price after the free months (about 38 dollars a month instead of 21). Wherever this record says East US 2, read North Central US.

The database alone is in Central US. North Central US accepted the request and then answered twice "We do not have sufficient capacity for the requested compute size in this region" for B1MS. With the leave of the owner to try the next regions in order (Central US, West US 3, Canada Central), the first one worked. B1MS costs 0.01921 an hour there, 14.02 a month after the free months instead of 12.41. The API and the database are in neighbouring regions; the time this adds to a request is measured in #18 and written in its result.

The database has no password: the server accepts Microsoft Entra tokens only, the applications sign in with their managed identity and the pipeline with its own (#18).

The migrations are applied by a manual job of Container Apps (`caj-moto-rental-migrate`), in the environment that exists. The firewall rule of the database admits Azure only, and since 2026-10-28 a runner of GitHub [may run outside Azure](https://docs.github.com/en/actions/reference/runners/github-hosted-runners); GitHub advises against allowing the address ranges of its runners. A job is charged like an application, by the second while it runs, inside the same free monthly allowance: one run of 0.25 vCPU and 0.5 GiB took 51 seconds. The security of this path is evaluated before a beta version ([milestones](../milestones.md), under IOC).

## Links

- Issue #12; requirements NFR-02 and NFR-08; risks RK-19 and RK-27.
- The prices as read: [evidence](../milestone-1/012-adr-azure/evidence/01-retail-prices.txt).
