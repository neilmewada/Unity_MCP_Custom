Problem: AI assistants that help build a game — writing code, building levels, placing objects, anything — often produce something subtly wrong, and can't reliably tell. Checking a screenshot isn't enough, and neither is trusting the AI's own report of what it did — we proved the AI can be totally self-consistent and still wrong.

Contribution: A verification system that checks the AI's actual work against the real state of the project — not the AI's opinion of its own work — so mistakes get caught automatically instead of needing a human to spot them. We built and proved this specifically for level design (placing and connecting objects in a game level) as our concrete example, but the approach — verify against real state, auto-correct, remember the fix — is meant to generalize to AI-assisted game development workflows overall, the same way it already works for AI coding assistants once they got compiler feedback instead of just trusting their own output.

| Deliverable | Date | Owner | Description |
|---|---|---|---|
| #1 | | | Build the validator (structured pass/fail feedback on placement, replacing screenshot-based checking); instrument and collect baseline data on the agent without it |
| #2 | | | Add the self-correction step (agent autonomously retries what the validator flags); first result comparing with vs. without the correction loop |
| #3 | | | Build the memory system (persists validated corrections, reused on future attempts); measure error rate across repeated attempts with vs. without memory |
| #4 | | | Assemble the full agentic workflow (validator + self-correction + memory together); freeze the task suite/spec used for the final comparison |
| #5 | | | Run the manual baseline (a person builds the same suite by hand, timed and quality/playability scored); run the full agentic workflow on the same suite |
| #6 | | | Project Report Write-up (split into chapters) |
