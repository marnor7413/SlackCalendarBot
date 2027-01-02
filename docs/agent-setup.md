# Agent setup

How the local coding agent used in this repository is set up, and why. The
results of working with it are in [evaluation.md](evaluation.md).

Addresses, host names and user names are left out on purpose, because this
repository is public. Last updated: 2027-01-02.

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
| Context length | 96000 tokens |
| Agent VM | Ubuntu 24.04, 4 cores, 8 GB RAM, 60 GB disk |
| SDK | .NET 10 |

## Decisions

| Decision | Why |
|---|---|
| Separate VM for the agent | A clear boundary to everything else. Can be restored or shut down |
| Local models only | The agent runs entirely on my own hardware. Other providers are denied in the configuration |
| Context length of 96000 | 32768 was the default and too short. With 64000 the agent had to compress its session several times in one task, read the same files again and finally invented names that did not exist |
| The same limit in OpenCode as in Ollama | Without a limit OpenCode assumes the model's own maximum. It then compresses the session too late and the replies are cut off |
| Low reasoning effort and `top_p` 0.95 for `qwen3.8:27b` | Ollama uses medium effort and `top_p` 1.0 when OpenCode sends nothing. Low tells the model to think briefly. 0.95 is the value Qwen recommends |
| Agent works against `develop` | Only the repository owner merges, and only the owner moves changes to `main` |
| Rules that start with what to do for each kind of message | Rules that contradicted each other made the agent reason about them instead of working |
| Rules in two files | The global file says how the agent works. `AGENTS.md` in the repository says what applies to the code |

### Memory use

The whole model must fit in VRAM to run fast:

| Model | Context | VRAM | Free of 31.8 GiB |
|---|---|---|---|
| `qwen3.8:27b` | 96000 | 24.0 GiB | 7.8 GiB |
| `qwen3-coder:30b` | 64000 | 23.8 GiB | 8.0 GiB |
| `gemma4:31b` | 64000 | 26.1 GiB | 5.7 GiB |

The context length in Ollama applies to all models. `qwen3-coder:30b` and
`gemma4:31b` have not been measured with 96000, so measure them before they are
used again. Their limit in OpenCode is still 64000. A lower limit in OpenCode
than in Ollama is safe, a higher one is not.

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
2. The agent presents a plan with phases and waits for approval. Plans are saved
   in [plans](plans) and follow [_template.md](plans/_template.md). An exact
   instruction is carried out directly, without a plan.
3. The agent creates a branch from `develop` and works on one phase at a time,
   preferably in a new session for each step. It commits and pushes as it works.
4. After each phase the agent stops, reports the result and waits for approval.
5. The agent opens a pull request against `develop` when asked.
6. The developer reviews, runs the tests and merges.

## Configuration files

Both files are owned by the administrator, so the agent can read but not change
them.

### Global AGENTS.md

````markdown
# Working rules

## Which rule applies
- My latest message takes precedence over this file and the repository's AGENTS.md. The exceptions are the rules under "Never", which always apply, and Active business rules. If my message conflicts with one of those, say so and ask.
- If two rules seem to conflict, choose the simplest reading, state it in one line and continue.
- Decide each question once. Reconsider it only if you learn something new.

## Choose how to work
Pick the first row that fits. Do not discuss the choice.

| My message | What you do |
|---|---|
| Asks a question or for a review | Answer. Change nothing. |
| Says exactly what to change, or approves something | Do it now. No questions and no plan. |
| Is a change in one file that does not affect behavior | Do it now. No questions and no plan. |
| Is a new feature, a change in behavior or a refactoring of several files | Requirements, then plan, then wait for my approval. |

## Requirements and plan
- Read the relevant documentation and code first. If I list which files to read, start with those and read another file only when you need it.
- If something that affects behavior, stored data or failure handling is missing, ask all questions at once and recommend an answer to each. Wait for my answers. If nothing is missing, go directly to the plan.
- Decide technical details yourself and state what you chose. Never present an assumption as a requirement.
- The plan has numbered phases. Each phase has a goal, the files affected and a verification criterion that can be checked. Keep phases small enough to finish in one session.
- When I approve the plan, save it as `docs/plans/<index>-<short-name>.md`. The index is the next free number, for example `0011-short-name.md`. Follow `docs/plans/_template.md` if it exists. Otherwise give every phase and step its own checkbox.

## Working in phases
- Do one phase at a time. End it by running its verification, commit and push, report the command and the result, then stop and wait for my approval.
- If a phase cannot be verified automatically, describe exactly what I should check.
- When I approve a phase, tick its checkbox and update the `## Status` section with the last completed phase, the next step and open questions.
- If the plan turns out to be wrong, stop and present a revised plan.
- When I ask where we were, read the plan file, `git status` and `git log --oneline -10`, summarize and wait.
- The plan with the highest index is the current work. Read an older plan only to trace a fault, pick up deferred work or find out why a decision was made.

## Stop and report
Stop, and tell me in at most five lines what you tried and what you need, when:
- the same build or test error remains after 3 attempts
- you are about to read a file for the third time without having changed it
- you have read what you need but cannot decide what to do

Before you investigate a suspected problem, prove that it exists with a failing build, a failing test or a reproducible error. If you cannot, say so and continue with the task.

## Git
- If you are on a working branch for the task, continue on it. Otherwise run `git fetch origin` and create one from `origin/develop`. If `origin/develop` does not exist, stop and ask.
- Name branches `feat/<short-name>`, `fix/<short-name>` or `chore/<short-name>`.
- You have standing permission to commit and push to your working branch. Commit after each small, complete step and push immediately. Use `git push -u origin <branch>` the first time.
- Write commit messages in English using Conventional Commits, with a subject of at most 50 characters.
- Before every commit, run the build, test and format commands in the repository's AGENTS.md. Do not commit if any of them fails. For changes only in documentation, review `git diff` instead.
- Open a pull request only when I ask, with `gh pr create --base develop`.

## Never
- Commit or push to main or develop, open a pull request against main, merge a pull request or force push.
- Write secrets, tokens or passwords to files, commits, logs or pull requests.
- Delete, skip or weaken a test to make it pass, or change a verification criterion to make it pass.
- Add a dependency without asking first.
- Change AGENTS.md unless the task asks for it.
- Claim something you have not read in the files or verified by running it.

If I must run a command myself, state on which machine and as which user.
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
          "limit": { "context": 96000, "output": 16000 },
          "settings": { "reasoningEffort": "low" },
          "body": { "top_p": 0.95 }
        },
        "qwen3-coder:30b": {
          "limit": { "context": 64000, "output": 16000 }
        },
        "gemma4:31b": {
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