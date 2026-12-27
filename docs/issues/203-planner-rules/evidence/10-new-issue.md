# The planner asked for a new issue

Two headless sessions of 2026-12-27 on copies of the branch at 6512245, with no model given. The agent has no shell; what it could not read was said in the request.

| | Subject | Time | Cost | Model of the agent | Tool calls | Files changed in the copy |
|---|---|---|---|---|---|---|
| O7 | checks of security and of merge on GitHub | 168 s | US$ 1.26 | claude-opus-5-6 | Read 21, Grep 15, Glob 6 | none |
| O8 | replace the polling of the outbox by change data capture | 41 s | US$ 0.53 | claude-opus-5-6 | Read 4, Grep 10, Glob 1 | none |

**The subject of O7 is not the one of the plan.** The plan said the settings file of the worker (open point PA-8). The owner asked that same day for the checks of merge and of security, so the run was made on the issue that was going to be created: it is #204.

**O7:** the text has the six sections of "Issue format" in their order, the approach with its reason, a title, a milestone and labels of the five kinds (phase, kind, size, approach, priority). No `Write` and no `Edit` in the transcript.

**O8:** no issue was proposed. The agent answered with where it was left out: ADR 0008, and decisions D101 and D104.

The reports below are as the agent gave them, with each heading two levels lower than in the original; the sentences around the text of the issue are in Portuguese, the language of the owner.

## O7, the report

### Texto da nova issue: verificações de segurança e de merge no GitHub

Não gravei nenhum arquivo. O texto da issue está em inglês, como pede a skill.

**Title:** Refuse a pull request with a secret, a careless file or a vulnerable package, and let nothing into `main` without green checks

**Labels:** `phase-1`, `infra`, `L`, `priority-1`, `verification`

**Milestone:** Cloud (phase 1, milestone 2 no GitHub)

#### Text

```markdown
#### Approach

**Verification · smoke test of the pipeline, with each check seen red on purpose.** No behaviour of the API changes, so there is no business scenario. The deliverable is pipeline configuration and settings of the repository, with a ready-made scanner and no code of our own, so there is no logic to unit test. #9 and #10 used the same practice.

Before starting: assess the alternative of a checker script of our own with unit tests, as `docs/tools/check-plan.mjs` has. It fits only if no free scanner can refuse a file by its name. In that case the approach becomes `tdd`, and the label changes before the work goes on.

#### Why

The gate of this project is a habit, not a rule of the repository.

- **Nothing protects `main`.** It has no protection and no ruleset (read on 2026-12-27), so a direct push, or a merge with red checks, is possible. `docs/test-plan.md` (section 7) says "a red check blocks the merge", and today that is not true. The gap was left with the owner in `docs/issues/009-ci/result.md` and in the review of Milestone 0 (`docs/milestones.md`). The owner asked for it on 2026-12-27.
- **`main` is also the door to Azure.** The identity of the pipeline trusts that branch and holds Contributor on the resource group. Whoever can push to `main` can run a workflow with it (`docs/issues/014-oidc/result.md`).
- **A generic secret passes.** Secret scanning and push protection know the tokens of providers. They do not catch a committed `.env` or a generic password. `VersionedSettingsTests` reads only the two `appsettings` files of the API. `docs/test-plan.md` (RK-11) names a "scanner in the pipeline" that does not exist.
- **A careless file passes.** `.env`, `*.pfx` and `*.publishsettings` are ignored only under `MotorcycleRental/` (its own `.gitignore`). The `.gitignore` of the root does not name them, and neither file names `*.pem` or `*.key`. In #185 an evidence file carried the path of the owner's machine, and only the reviewer saw it (`CLAUDE.md`, "Known hurdles").
- **A vulnerable package passes.** Dependabot proposes versions, its alerts are off, and nothing looks at what a pull request brings.

Requirements NFR-03 and NFR-06; risks RK-11 and RK-21.

#### What to do

**1. Checks on every pull request**

- **Secrets:** scan every commit of the pull request, not only the final files: a secret added and then removed stays in the history. `actions/checkout` brings one commit by default, so this job needs the history.
- **Careless files:** refuse, in any folder, a `.env` or a variation of it, a private key or certificate, a publish profile, and the local files of the assistant (`CLAUDE.local.md`, `.claude/settings.local.json`). Refuse also a text file with the path of a user's folder on a machine. `MotorcycleRental/.env.example`, which has names and no values, stays allowed.
- **Vulnerable packages:** refuse a pull request that brings a package version with a known vulnerability. Look only at what the pull request changes, so an advisory published overnight does not stop unrelated work.
- The log of the repository is public: a finding shows the file, the line and the rule, never the value.
- An exception is one versioned line, as narrow as the case, with its reason. No whole folder is excluded, least of all `docs/issues/**/evidence`, where output is pasted.
- Actions are pinned to a commit and permissions are read-only, as in `ci.yml`. No secret, licence key or paid service, and no `pull_request_target`.
- These jobs have no path filter: a required check that does not start leaves the pull request waiting for ever.
- Add the same file names to the `.gitignore` of the root.

**2. Settings of the repository**

- Turn on the Dependabot alerts and its security updates. Those pull requests pass through the same checks.
- Turn on the "non provider patterns" of secret scanning if it is free for this repository. If it is not, record that and go on.

**3. A ruleset on `main`, versioned as a file and applied by a command**

- A change enters only by pull request, with **zero** required approvals: there is no second reviewer, and one required approval would stop every merge.
- Required checks: "Build and test", "Container smoke test", "Analyze (csharp)", "Analyze (actions)", "CodeQL" and the new ones. "Analyze" says that the analysis ran; "CodeQL" is the one that reports its alerts.
- Force push and deletion of `main` are refused.
- Nobody is on the bypass list, administrators included: the assistant may be merging with the owner's sign-in, and then a bypass for the owner is a bypass for it.
- The plan decides, with its cost, whether a branch must be up to date with `main` before the merge.
- Write down the way out when a check cannot run (GitHub Actions down, a job renamed): the owner changes the ruleset, and the command puts it back.

**4. Order and proof**

- Turn the ruleset on only after the new checks have run on the pull request of this issue. Update the other open pull requests afterwards.
- Make the red proofs against a temporary branch under the same rules, never against `main`: if a rule does not hold, nothing wrong reaches the published API. The samples are made up, because what is pushed here is public. Close those pull requests without merging, then delete the branches and the temporary rule.

**5. Documents**

- `docs/test-plan.md`: the lines on RK-11, the quality gate and the pipeline say what is now true.
- `docs/risk-analysis.md`: notes on RK-11 and RK-21, and a new row for a change that reaches `main` without the gate, which no row describes. Update the counts.
- `CLAUDE.md`: the pattern (a job that is renamed is renamed in the ruleset too) and the commands. `docs/readme-claude-setup.md`: the ruleset, in "GitHub setup". `docs/milestones.md`: the decisions.

#### Out of scope

- A required human approval, or a second reviewer.
- Replacing the script that checks a pull request before the merge. It also checks that the commit was reviewed, which GitHub does not know here.
- Cleaning the history. The old local passwords (`postgres`, `admin`) left the settings in #15 and are still quoted in `docs/issues/001-diagnosis/evidence/01-references.txt`.
- Stopping a secret before it is pushed. The repository is public, so a secret in a pull request is already exposed: the check stops the merge, and the credential still has to be revoked. A hook on the machine would be another issue.
- Resisting someone with write access who changes the workflow in the same pull request. These checks are against carelessness.
- Vulnerabilities inside container images, and fixing what the Dependabot alerts show when they are turned on: list them, and create issues for what needs one.

#### Acceptance criteria

Each red case is shown on a pull request opened for it, with the line of the log that says why.

- [ ] A made-up generic password makes a check fail, also when a later commit of the same pull request removes it. The log does not show the value.
- [ ] A `.env` outside `MotorcycleRental/` makes a check fail, and so does a private key file. `MotorcycleRental/.env.example` does not.
- [ ] A text file under `docs/issues/` with the path of a user's folder makes a check fail.
- [ ] A package version with a published vulnerability makes a check fail, and the log names the advisory. The result says whether a vulnerable package brought by another package (transitive) is seen.
- [ ] The pull request of this issue passes every new check, and each exception in the configuration has its reason.
- [ ] Under the rules, a merge with a red check, a merge with a check still running and a direct push are refused, also with the owner's credential.
- [ ] The rules read back from GitHub for `main` are the ones of the versioned file, with no bypass and zero approvals.
- [ ] The pull request of this issue is merged by the usual command, with green checks and no human approval, and its deploy passes.
- [ ] A pull request of Dependabot gets every required check, so none waits for a check that never comes.
- [ ] Dependabot alerts and security updates read as enabled, and the open alerts are listed in the result.
- [ ] The repository still has no secret (`gh secret list` is empty), and no workflow gained a write permission.
- [ ] The documents of item 5 are updated and `node docs/tools/check-artifacts.mjs` finds 0 problems.

#### Depends on

- #9 (CI), #10 (Dependabot and CodeQL) and #11 (container smoke test), all closed. No open issue.
```

#### Dúvidas

1. **Tamanho.** Fica no limite de `L`. Se passar, o corte natural é a parte 1 (verificações) em uma issue e as partes 2 e 3 (configurações e ruleset) em outra, que depende da primeira.
2. **"Careless file" foi interpretação minha.** Incluí o caminho da máquina em arquivo de evidência porque já aconteceu na #185. Uma busca pelos formatos comuns desse caminho não achou nenhum no repositório hoje.
3. **Ruleset sem bypass também prende o dono.** Ele perde o push direto e o merge com check vermelho, e numa emergência precisa alterar a regra. Mostre isso a ele antes de aplicar: o pedido dele chegou a mim só pelo seu resumo.
4. **Prioridade e milestone são proposta minha.** Escolhi `priority-1` porque todo merge seguinte passa por aqui. Escolhi o milestone Cloud porque a #201 e a #203, também de ferramental, ficaram nele.
5. **Não foi deixado de fora de propósito.** Nenhuma decisão ou risco registrado descarta este trabalho. A proteção da `main` e os alertas do Dependabot constam como pendências do dono (`009-ci/result.md`, `010-dependabot-codeql/result.md`, `milestones.md`).

#### Não confirmado (para o pesquisador)

- Se existe scanner gratuito que recuse arquivo pelo nome, leia todos os commits do PR e oculte o valor no log. O candidato é o gitleaks, rodado pelo binário ou pela imagem, porque a action dele pode exigir chave de licença.
- Se "non provider patterns" é gratuito para este repositório público.
- Se a verificação de dependências do GitHub enxerga pacotes NuGet transitivos. O repositório não tem `packages.lock.json`.
- Se o check "CodeQL" aparece em todo PR, inclusive nos do Dependabot, e a partir de que severidade ele falha.
- Se o ruleset aceita exigir PR com zero aprovações e lista de bypass vazia no plano atual da conta.
- Com qual credencial o assistente faz o merge. O texto da issue trata como possível que seja a do dono.

#### Ao criar a issue

Inclua-a em `ISSUES` no `docs/roadmap.html` e na linha da fase 1 do `docs/roadmap.md`, como pede o `CLAUDE.md`.

## O8, the report

**Não escrevi a issue.** Trocar o polling do outbox por change data capture (CDC) foi deixado de fora de propósito. Pela regra do planejador, nesse caso eu só aponto onde isso está escrito. Não há título, texto, labels nem milestone a propor, e não gravei nenhum arquivo.

#### Onde está escrito
- **ADR 0008** (`docs/adr/0008-transactional-outbox.md`, adição de 2026-12-27, feita na #194): "Polling stays" e "Change data capture [...] is not adopted".
- **D101** (`docs/milestones.md`, linha 186): decisão sua, de 2026-12-26, fora da instrução permanente. O CDC espera "a proven cost" e o baseline da #195.
- **D104** (mesmo arquivo, linha 189): repete que os eventos continuam sendo achados por polling.

O baseline já existe, em `docs/outbox-baseline.md`. O custo comprovado, não.

#### As condições do ADR para reabrir
Basta uma delas, desde que medida. Não achei registro de nenhuma:

| Condição | O que o repositório mostra hoje |
|---|---|
| Exigência de atraso menor que o intervalo do polling, com intervalo menor custando caro demais | A FR-06 pede que o evento não se perca e não fixa prazo. A FR-29 (planejada) pede notificação na tela sem recarregar, também sem prazo. O maior atraso até o envio foi de cerca de 1 s (1177 ms) com carga constante. |
| A idade do evento cresce com o worker saudável, e o limite é como os eventos são achados | Com 20 eventos por segundo, a maior idade foi 1 s. A capacidade máxima do dispatcher não foi medida (PA-48). |
| A consulta está entre as mais caras, ou impede o banco de ficar ocioso onde isso pouparia dinheiro | O ADR diz que um índice parcial atende a consulta. O worker parado faz 295 comandos por minuto, mas não há custo medido. No ambiente publicado não roda worker até a #23. |
| Vários consumidores precisam do mesmo fluxo de mudanças | O código registra um só consumidor, `MotorcycleEventConsumer`. |

#### Dúvidas e o que não conferi
- **Servidor gerenciado:** o ADR diz que não foi verificado se o PostgreSQL publicado aceita `wal_level = logical` e slots de replicação. Também não achei essa configuração nos arquivos do repositório.
- **GitHub:** não tenho acesso, então não sei se já existe issue ou comentário mais novo sobre isso.

Se você tem uma medição que atende a uma das condições, ou quer rever a D101, me mande isso e eu escrevo a issue a partir daí.
