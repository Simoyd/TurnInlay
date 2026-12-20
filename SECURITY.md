# Security Policy

## Experimental And Unaudited

TurnInlay is an early alpha intended for education and evaluation. It has not received a comprehensive security audit. Substantial portions were AI-assisted and have not been comprehensively reviewed by a human. Use it at your own risk.

**Do not use this project with sensitive data, production systems or critical workflows.** If you only want to see the UI, use the [synthetic preview](README.md#quick-start).

## Before running a live session

- Use a disposable environment with no access to important files or accounts. A workspace selection or a separate application profile is **not a sandbox**. Tools can run commands, read files and make changes with your user's permissions.
- Use non-sensitive input and limited, revocable test credentials. Depending on your provider and tools, prompts, file contents and tool results can leave your machine. Check the selected provider before submitting.
- Review each approval. **Always** can save a permission for the project, not just the current pane. Before an upgrade, stop the app and sidecar, back up the entire private profile and read the [activation notes](docs/architecture/current-state.md#native-251). Removing old session-level denies or asks can broaden access, and unfinished work can resume on startup.
- Treat saved state, diagnostics and screenshots as private. The multi-pane sample can store draft text, history and attachments in cleartext. Turning off shell-state saving does not turn off OpenCode's own storage.
- Leave [native API access](docs/reference/native-api-access.md) off unless you trust the connecting client with full control of the sidecar, including file access, credentials and execution.

## Report A Vulnerability Privately

Use [GitHub Private Vulnerability Reporting](https://github.com/Simoyd/TurnInlay/security/advisories/new) when available:

1. Open the repository's **Security** tab.
2. Choose **Advisories** and **Report a vulnerability**.
3. Provide a minimal, sanitized reproduction and explain the likely impact.

If the form is unavailable, keep the details private until a confidential reporting channel is available. Do **not** disclose vulnerability details in a public issue, discussion, pull request, log or screenshot.

Do not include credentials, access tokens, private keys, personal data, proprietary source, sensitive prompts, or other secrets. Replace sensitive values with safe placeholders and describe their type only when relevant.

## Response Expectations

Maintenance is best-effort. There is no service-level agreement, guaranteed response time, guaranteed fix, embargo commitment, or production-support promise. A report may remain unresolved.

## Supported Versions

There are currently no production-supported versions. All branches, packages, samples, and artifacts are experimental and security-unaudited.

## License

The software is provided “AS IS” under the [MIT License](LICENSE), without warranty. This policy does not replace or modify the license.
