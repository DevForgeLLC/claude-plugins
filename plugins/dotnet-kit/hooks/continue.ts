import type { Register } from 'claude-code'

// Names its own command: with both kits installed, the same text would make each one clear and continue.
const SAVE = `Prepare for /clear (/dotnet-continue); this conversation is about to be erased.
1. Check the project wiki against this session: decisions, the user's answers and instructions, findings, and build or tool recipes that aren't recorded yet. Add what's missing, following the wiki's rules. No wiki? Skip this step.
2. Last, overwrite docs/wiki/handoff.md, even if it looks current: the goal, what's done, uncommitted changes, open questions, and the next step.
Do no other work. If subagents or background commands are still running, don't write the handoff; say what to wait for. The clear happens by itself once the handoff is written.`

// /dotnet-continue: save to the wiki, /clear, and "continue" in one step. The SessionStart hook restores the workflow after the clear.
export const register: Register = on => {
  let save: { turnId: string; since: number } | undefined

  on('session.start', async ($, e, next) => {
    await $.command.register({ name: 'dotnet-continue', description: 'Update the wiki and handoff, clear the conversation, then continue (dotnet-kit)' })
    return next(e)
  })

  on('command.run', { command: 'dotnet-continue' }, async $ => {
    // A command can't start a turn or run another command while it holds this one, so both wait until it has returned.
    $.clock.after(200, async () => {
      await $.prompt.submit({ text: SAVE, asUser: true })
    })
    return { text: 'Saving to the wiki, then clearing and continuing.' }
  })

  // Remember which turn is the save, so no other turn's end can clear the conversation.
  on('turn.start', async ($, e, next) => {
    if (e.agentId === undefined && e.text.includes(SAVE)) save = { turnId: e.turnId, since: await $.clock.now() }
    return next(e)
  })

  on('turn.complete', async ($, e, next) => {
    if (save === undefined || e.turnId !== save.turnId) return next(e)
    const { since } = save
    save = undefined
    const result = await next(e)

    // Clear only on proof: a handoff written during this turn, and no agent whose work would be lost.
    const handoff = await $.fs.stat(`${await $.session.root()}/docs/wiki/handoff.md`).catch(() => undefined)
    const isBusy = (await $.agent.list()).some(a => a.status === 'running' || a.status === 'waiting')
    if (e.reason !== 'answer' || handoff === undefined || handoff.mtimeMs < since || isBusy) {
      $.ui.toast(`Not cleared: ${isBusy ? 'subagents are still running' : 'the handoff was not saved'}. Run /dotnet-continue again when ready.`, { timeoutMs: 15000 })
      return result
    }
    $.clock.after(200, async () => {
      await $.command.run({ command: 'clear' })
      await $.prompt.submit({ text: 'continue', asUser: true })
    })
    return result
  })
}
