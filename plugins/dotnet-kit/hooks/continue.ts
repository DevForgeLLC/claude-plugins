import type { EngineInterface, Register } from 'claude-code'

// Names its own command: with both kits installed, the same text would make each one clear and continue.
const SAVE = `Prepare for /clear (/dotnet-continue); this conversation is about to be erased.
1. Check the project wiki against this session: decisions, the user's answers and instructions, findings, and build or tool recipes that aren't recorded yet. Add what's missing, following the wiki's rules. No wiki? Skip this step.
2. Last, overwrite docs/wiki/handoff.md, even if it looks current: the goal, what's done, uncommitted changes, open questions, and the next step.
Do no other work. If subagents or background commands are still running, don't write the handoff; say what to wait for. The clear happens by itself once the handoff is written.`

const isAgentBusy = async ($: EngineInterface) => (await $.agent.list()).some(a => a.status === 'running' || a.status === 'waiting')

const isHandoffSavedSince = async ($: EngineInterface, since: number) => {
  const handoff = await $.fs.stat(`${await $.session.root()}/docs/wiki/handoff.md`).catch(() => undefined)
  return handoff !== undefined && handoff.mtimeMs >= since
}

// A command or turn can't start a turn or run another command while it is still ending, so the clear waits until it has.
const clearAndContinue = ($: EngineInterface) => {
  $.clock.after(200, async () => {
    await $.command.run({ command: 'clear' })
    await $.prompt.submit({ text: 'continue', asUser: true })
  })
}

// /dotnet-continue: save to the wiki (unless the last turn just did), /clear, and "continue" in one step. The SessionStart hook restores the workflow after the clear.
export const register: Register = on => {
  let save: { turnId: string; since: number } | undefined
  let lastTurn: { turnId: string; since: number; isAnswered: boolean } | undefined

  on('session.start', async ($, e, next) => {
    await $.command.register({ name: 'dotnet-continue', description: 'Update the wiki and handoff if they are not fresh, clear the conversation, then continue (dotnet-kit)' })
    return next(e)
  })

  on('command.run', { command: 'dotnet-continue' }, async $ => {
    if (lastTurn?.isAnswered && (await isHandoffSavedSince($, lastTurn.since)) && !(await isAgentBusy($))) {
      clearAndContinue($)
      return { text: 'The handoff was just saved, so clearing and continuing.' }
    }
    // A command can't start a turn while it runs, so the prompt waits until it has returned.
    $.clock.after(200, async () => {
      await $.prompt.submit({ text: SAVE, asUser: true })
    })
    return { text: 'Saving to the wiki, then clearing and continuing.' }
  })

  // Remember which turn is the save, so no other turn's end can clear the conversation.
  on('turn.start', async ($, e, next) => {
    if (e.agentId !== undefined) return next(e)
    lastTurn = { turnId: e.turnId, since: await $.clock.now(), isAnswered: false }
    if (e.text.includes(SAVE)) save = lastTurn
    return next(e)
  })

  on('turn.complete', async ($, e, next) => {
    if (lastTurn?.turnId === e.turnId) lastTurn.isAnswered = e.reason === 'answer'
    if (save === undefined || e.turnId !== save.turnId) return next(e)
    const { since } = save
    save = undefined
    const result = await next(e)

    // Clear only on proof: a handoff written during this turn, and no agent whose work would be lost.
    const isBusy = await isAgentBusy($)
    if (e.reason !== 'answer' || isBusy || !(await isHandoffSavedSince($, since))) {
      $.ui.toast(`Not cleared: ${isBusy ? 'subagents are still running' : 'the handoff was not saved'}. Run /dotnet-continue again when ready.`, { timeoutMs: 15000 })
      return result
    }
    clearAndContinue($)
    return result
  })
}
