import type { Plugin } from "@opencode-ai/plugin"

const deniedTools = new Set(["bash", "lsp", "webfetch", "websearch"])

export default (async () => ({
  "tool.execute.before": async (input) => {
    if (deniedTools.has(input.tool)) {
      throw new Error(`Repository policy denies the ${input.tool} tool.`)
    }
  },
})) satisfies Plugin
