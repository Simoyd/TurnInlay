import assert from "node:assert/strict"
import { pathToFileURL } from "node:url"

const guardUrl = pathToFileURL(
  new URL("../tools/OpenCodeAvalonia.OpenCodePolicy/deny-agent-execution.ts", import.meta.url).pathname,
)
const guardModule = await import(guardUrl.href)
const hooks = await guardModule.default()

assert.equal(typeof hooks["tool.execute.before"], "function")
assert.equal(Object.hasOwn(hooks, "tool"), false)

for (const tool of ["bash", "lsp", "webfetch", "websearch"]) {
  await assert.rejects(
    hooks["tool.execute.before"]({ tool }, { args: {} }),
    new RegExp(`Repository policy denies the ${tool} tool\\.`),
  )
}

await hooks["tool.execute.before"]({ tool: "read" }, { args: {} })
console.log("OpenCode deny-only guard behavior passed.")
