# Agent setup

How the local coding agent used in this repository is set up, and why. The
results of working with it are in [evaluation.md](evaluation.md).

Addresses, host names and user names are left out on purpose, because this
repository is public. Last updated: 2027-01-01.

## Overview

The goal is to let an AI agent write .NET code with local models only and
without being able to harm the rest of the home network or the repository.

```mermaid
flowchart LR
    PC["Developer computer<br/>review and merge"] -->|SSH| VM
    subgraph Proxmox
        VM["Agent VM<br/>OpenCode, .NET SDK, git, gh"]
        LLM["LLM VM<br/>Ollama, RTX 5090"]
    end
    VM -->|model calls| LLM
    VM -->|branches and pull requests| GH["GitHub"]
    VM -.-x|blocked| LAN["Rest of the home network"]
```

| Part | Value |
|---|---|
| Coding agent | OpenCode 2.6.7 |
| Model server | Ollama 0.40.6 |
| GPU | RTX 5090, 32 GB VRAM |
| Main model | `qwen3.8:27b` |
| Also evaluated | `gemma4:31b`, `qwen3-coder:30b` |
| Context length | 64000 tokens |
| Agent VM | Ubuntu 24.04, 4 cores, 8 GB RAM, 60 GB disk |
| SDK | .NET 10 |

## Decisions

| Decision | Why |
|---|---|
| Separate VM for the agent | A clear boundary to everything else. Can be restored or shut down |
| Local models only | The agent runs entirely on my own hardware. Other providers are denied in the configuration |
| Context length of 64000 | The default of 32768 was too short. The agent lost the beginning of the task |
| Agent works against `develop` | Only the repository owner merges, and only the owner moves changes to `main` |
| Rules in two files | The global file says how the agent works. `AGENTS.md` in the repository says what applies to the code |

### Memory use

The whole model must fit in VRAM to run fast. Measured with a context of 64000:

| Model | VRAM | Free of 31.8 GiB |
|---|---|---|
| `qwen3.8:27b` | 21.9 GiB | 10.0 GiB |
| `qwen3-coder:30b` | 23.8 GiB | 8.0 GiB |
| `gemma4:31b` | 26.1 GiB | 5.7 GiB |

No two of the models fit at the same time, so Ollama has to unload one before it
loads another. How the models compare in practice is described in
[evaluation.md](evaluation.md#model-comparison).

## Protection

The protection has several layers, so that a mistake in one is not enough to
cause harm.

| Layer | Protects against |
|---|---|
| Own VM | Access to the developer's files and logins |
| Own user without administrator rights | Changes to the system, the firewall or the agent's own rules |
| Firewall that only allows the model server, DNS and the internet | Access to the rest of the home network |
| Branch protection on GitHub | Direct pushes, force pushes and deletion of `main` and `develop` |
| Access token limited to this repository | Access to other repositories and settings |
| Permissions in OpenCode | Mistakes, for example force push |

Permissions in OpenCode and rules in `AGENTS.md` guide the agent. They are not a
security boundary, because a test run can execute any code. The VM, the firewall
and GitHub are the real boundaries.

## How the work is done

1. The developer describes a task.
2. The agent presents a plan with phases and waits for approval.
3. The agent creates a branch from `develop` and works on one phase at a time.
   It commits and pushes as it works.
4. After each phase the agent stops, reports the result and waits for approval.
5. The agent opens a pull request against `develop` when asked.
6. The developer reviews, runs the tests and merges.

## Configuration files

Both files are owned by the administrator, so the agent can read but not change
them.

### Global AGENTS.md

````markdown
# Working rules

## Way of working
- Requirements before plan. For a new feature, or a change in behavior, read the relevant documentation in the repository first. Then list, briefly:
  1. What I have stated, with the source (my message, a business rule or a decision in the repository).
  2. What is missing or ambiguous, as questions. Ask all of them at once, explain what each answer affects and recommend an answer.
  3. What you assume. Never present an assumption as a requirement.
  Wait for my answers before you present a plan.
- Always ask about: what is out of scope, what happens when something fails, which data is stored and where, and any new dependency.
- Skip this step when my message already answers these points. Say so in one line and go directly to the plan. Do not ask about details that have no effect on behavior.
- Plan first. Before changing any file, present a plan with numbered phases. Give each phase a goal, the files or areas affected and a verification criterion that can be checked. Wait for my approval.
- Skip the plan only when the task changes a single file and does not change behavior, for example a typo or a comment.
- Work on one phase at a time. Do not start work that belongs to a later phase.
- End each phase by running its verification. Commit and push all remaining work. Report the command, the result and what changed. Then stop and wait for my approval before the next phase.
- If a verification fails, fix it within the same phase. Never change the criterion to make it pass.
- If a phase cannot be verified automatically, say so and describe exactly what I should check.
- If the plan turns out to be wrong, stop and present a revised plan.
- If I must run a command myself, state on which machine and as which user.
- When I approve a plan, create the branch and save the plan as `docs/plans/<index>-<short-name>.md`, using the short name from the branch and index to know the order of actions historically, i.e. 0001-MyBranchName.md. List every phase as a checkbox with its verification criterion.
- When a phase is verified, tick its checkbox and update a `## Status` section with the last completed phase, the next step and any open questions.
- When I ask where we were, read the plan file, `git status` and `git log --oneline -10`. Summarize the status and wait for my approval before continuing. If the plan file and the code disagree, say so.
- The plan with the highest index is the current work (in progress or just finished). All lower-index plans are completed history. Do not load completed plans into context by default. Consult an older plan only when fault-tracing something, picking up deferred work, or needing why a past decision was made.
- Before you investigate a suspected problem, prove that it exists with a failing build, a failing test or a reproducible error. If you cannot, say so and continue with the task. Do not search old commits or plans for a problem you have not proven.

## Git
- Never commit or push to main or develop. Before changing any file, run `git fetch origin` and create a new branch from `origin/develop`.
- If `origin/develop` does not exist, stop and ask. Do not use main instead.
- Name branches `feat/<short-name>`, `fix/<short-name>` or `chore/<short-name>`.
- Write commit messages in English using Conventional Commits, with a subject of at most 50 characters.
- Commit and push often so that I can review the work locally while it is in progress. You have standing permission to commit and push to your working branch without asking.
- Commit after each small, complete step that can be reviewed on its own. Push immediately after each commit. Use `git push -u origin <branch>` the first time.
- Do not open a pull request unless I ask for it. When I ask, use `gh pr create --base develop`.
- Never open a pull request against main. Only the repository owner moves changes from develop to main.
- Never merge a pull request. The repository owner reviews and merges.
- Never force push.

## Quality
- Before every commit, run the build and test commands listed in the repository's AGENTS.md. Do not commit if any of them fails.
- If the repository has no AGENTS.md or it lists no such commands, stop and ask which commands to use.
- Do not change AGENTS.md unless the task asks for it.
- Never delete, skip or weaken a test to make it pass.
- Add or update tests for every behavior change.
- Do not add new dependencies without asking first.

## Secrets
- Never write secrets, tokens or passwords to files, commits, logs or pull requests.

## When stuck
- If a requirement is unclear, stop and ask.
- If the same build or test error remains after 3 attempts, stop. Report the error, what you tried and the likely cause.
````

### opencode.jsonc

The last matching permission wins. The list therefore starts by asking about
everything and then makes exceptions.

```jsonc
{
  "$schema": "https://opencode.ai/config.json",
  "model": "ollama/qwen3.8:27b",
  "instructions": ["/etc/opencode/AGENTS.md"],
  "providers": {
    "ollama": {
      "settings": {
        "baseURL": "http://<ollama-host>:11434/v1"
      },
      "models": {
        "qwen3.8:27b": {
          "limit": { "context": 64000, "output": 16000 }
        },
        "gemma4:31b": {
          "limit": { "context": 64000, "output": 16000 }
        },
        "qwen3-coder:30b": {
          "limit": { "context": 64000, "output": 16000 }
        }
      }
    }
  },
  "permissions": [
    { "action": "shell", "resource": "*", "effect": "ask" },
    { "action": "shell", "resource": "ls *", "effect": "allow" },
    { "action": "shell", "resource": "mkdir *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet new *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet sln *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet restore *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet build *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet test *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet format *", "effect": "allow" },
    { "action": "shell", "resource": "dotnet --version", "effect": "allow" },
    { "action": "shell", "resource": "git branch --show-current", "effect": "allow" },
    { "action": "shell", "resource": "git branch -a", "effect": "allow" },
    { "action": "shell", "resource": "git remote -v", "effect": "allow" },
    { "action": "shell", "resource": "pwd", "effect": "allow" },
    { "action": "shell", "resource": "echo *", "effect": "allow" },
    { "action": "shell", "resource": "tail *", "effect": "allow" },
    { "action": "shell", "resource": "head *", "effect": "allow" },
    { "action": "shell", "resource": "grep *", "effect": "allow" },
    { "action": "shell", "resource": "wc *", "effect": "allow" },
    { "action": "shell", "resource": "git status *", "effect": "allow" },
    { "action": "shell", "resource": "git diff *", "effect": "allow" },
    { "action": "shell", "resource": "git log *", "effect": "allow" },
    { "action": "shell", "resource": "git fetch *", "effect": "allow" },
    { "action": "shell", "resource": "git switch *", "effect": "allow" },
    { "action": "shell", "resource": "git add *", "effect": "allow" },
    { "action": "shell", "resource": "git commit *", "effect": "allow" },
    { "action": "shell", "resource": "git push *", "effect": "allow" },
    { "action": "shell", "resource": "git push *--delete*", "effect": "ask" },
    { "action": "shell", "resource": "git push -d *", "effect": "ask" },
    { "action": "shell", "resource": "git push * -d *", "effect": "ask" },
    { "action": "shell", "resource": "git push *--mirror*", "effect": "ask" },
    { "action": "shell", "resource": "git push * :*", "effect": "ask" },
    { "action": "shell", "resource": "git push * main", "effect": "deny" },
    { "action": "shell", "resource": "git push *:main", "effect": "deny" },
    { "action": "shell", "resource": "git push * develop", "effect": "deny" },
    { "action": "shell", "resource": "git push *:develop", "effect": "deny" },
    { "action": "shell", "resource": "git push *refs/heads/main", "effect": "deny" },
    { "action": "shell", "resource": "git push *refs/heads/develop", "effect": "deny" },
    { "action": "shell", "resource": "git push *--force*", "effect": "deny" },
    { "action": "shell", "resource": "git push -f *", "effect": "deny" },
    { "action": "shell", "resource": "git push * -f *", "effect": "deny" },
    { "action": "shell", "resource": "git push * +*", "effect": "deny" },
    { "action": "shell", "resource": "gh pr create *", "effect": "allow" },
    { "action": "shell", "resource": "gh pr merge *", "effect": "deny" },
    { "action": "shell", "resource": "gh api *", "effect": "deny" },
    { "action": "shell", "resource": "gh auth *", "effect": "deny" },
    { "action": "shell", "resource": "*.env", "effect": "deny" },
    { "action": "shell", "resource": "*.env *", "effect": "deny" },
    { "action": "read", "resource": "*.env", "effect": "deny" },
    { "action": "read", "resource": "*.env.*", "effect": "deny" },
    { "action": "read", "resource": "*.env.example", "effect": "allow" },
    { "action": "external_directory", "resource": "*", "effect": "ask" }
  ],
  "policies": [
    { "action": "provider.use", "resource": "*", "effect": "deny" },
    { "action": "provider.use", "resource": "ollama", "effect": "allow" }
  ]
}
```