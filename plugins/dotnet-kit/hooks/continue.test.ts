import { expect, mock, test } from 'claude-code/testing'

// Runs /dotnet-continue against a fake engine and returns the commands and prompts it sent.
const drive = async ($: any, on: any, given: { mtimeMs: number; agents: string[]; reason?: string; endingTurn?: string; savedBy?: string; lastTurn?: string }) => {
  const sent: string[] = []
  const clock = mock.clock(on, { now: 1000 })
  on('command.register', () => ({ value: { command: 'dotnet-continue' } }))
  on('session.start', (_: any, e: any) => ({ cwd: e.cwd }))
  on('session.root', () => ({ value: '/repo' }))
  on('fs.stat', () => ({ value: { kind: 'file', size: 1, mtimeMs: given.mtimeMs, isLink: false } }))
  on('agent.list', () => ({ value: given.agents.map(status => ({ id: 'a', status })) }))
  on('ui.toast', () => ({ value: undefined }))
  on('command.run', (_: any, e: any) => (sent.push('/' + e.command), { text: '' }))
  on('prompt.submit', (_: any, e: any) => (sent.push(e.text), { text: e.text }))
  on('turn.start', (_: any, e: any) => ({ turnId: e.turnId }))
  on('turn.complete', () => ({ text: '' }))

  await $.session.start({ cwd: '/repo', surface: 'vscode', isInteractive: true })
  if (given.lastTurn) {
    await $.turn.start({ text: 'work', turnId: 'work' })
    await $.turn.complete({ reason: given.lastTurn, answer: '', durationMs: 1, isAborted: false, turnId: 'work' })
  }
  await $.command.run({ command: 'dotnet-continue' })
  await clock.advance(200)
  if (sent[0] === '/clear') return sent
  await $.turn.start({ text: sent[0].replace('/dotnet-continue', given.savedBy ?? '/dotnet-continue'), turnId: 'save' })
  await $.turn.complete({ reason: given.reason ?? 'answer', answer: '', durationMs: 1, isAborted: false, turnId: given.endingTurn ?? 'save' })
  await clock.advance(200)
  return sent.map(s => (s.startsWith('Prepare for /clear') ? 'save' : s))
}

test('clears and continues once the handoff is saved', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: ['completed'] })).toEqual(['save', '/clear', 'continue'])
})
test('keeps the conversation when the handoff is old', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 10, agents: [] })).toEqual(['save'])
})
test('keeps the conversation while a subagent runs', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: ['running'] })).toEqual(['save'])
})
test('keeps the conversation when another turn ends', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: [], endingTurn: 'other' })).toEqual(['save'])
})
test("ignores the other kit's save", async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: [], savedBy: '/unity-continue' })).toEqual(['save'])
})
test('keeps the conversation when the save was interrupted', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: [], reason: 'aborted' })).toEqual(['save'])
})
test('clears without a save turn when the last turn wrote the handoff', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: ['completed'], lastTurn: 'answer' })).toEqual(['/clear', 'continue'])
})
test('saves first when the handoff is older than the last turn', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 10, agents: [], lastTurn: 'answer' })).toEqual(['save'])
})
test('saves first when the last turn was interrupted', async ($, on) => {
  expect((await drive($, on, { mtimeMs: 5000, agents: [], lastTurn: 'aborted' }))[0]).toBe('save')
})
test('does not skip the save while a subagent runs', async ($, on) => {
  expect(await drive($, on, { mtimeMs: 5000, agents: ['running'], lastTurn: 'answer' })).toEqual(['save'])
})
