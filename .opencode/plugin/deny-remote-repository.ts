import type { Plugin } from "@opencode-ai/plugin"

const localExecutor = /^bash scripts\/agent-local-exec\.sh(?:\s|$)/

export default (async () => ({
  "tool.execute.before": async (input, output) => {
    if (input.tool === "bash") {
      const command = typeof output.args.command === "string" ? output.args.command : ""
      if (!localExecutor.test(command)) {
        throw new Error("Repository policy denies unsandboxed shell execution. Use scripts/agent-local-exec.sh.")
      }
    }

    if (input.tool === "webfetch" || input.tool === "websearch") {
      throw new Error("Repository policy denies agent network retrieval.")
    }
  },
  "shell.env": async (_input, output) => {
    output.env.GIT_ALLOW_PROTOCOL = ""
    output.env.GIT_TERMINAL_PROMPT = "0"
    output.env.GIT_ASKPASS = "/bin/false"
    output.env.PIP_NO_INDEX = "1"
    output.env.npm_config_offline = "true"
    output.env.YARN_ENABLE_NETWORK = "0"
  },
})) satisfies Plugin
