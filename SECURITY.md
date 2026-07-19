# Security Policy

## Supported versions

AutoWin and WinAutomator are pre-1.0. Security fixes are applied to the current main branch; older commits and unpublished builds are not maintained as supported releases.

## Reporting a vulnerability

After the GitHub repository is created, report vulnerabilities privately through GitHub's **Security** tab and **Report a vulnerability** flow. Do not open a public issue for a problem that could expose credentials, execute unintended automation, bypass a script access policy, or alter files/applications without the user's intended confirmation.

Include:

- the affected commit or version;
- operating system and packaging mode;
- a minimal reproduction using synthetic data;
- expected and actual behavior;
- potential impact;
- any suggested mitigation.

Do not attach real credentials, employer data, private recordings, or proprietary scripts.

## Automation safety

WinAutomator runs with the current user's permissions and can control applications, send input, use the clipboard, operate browsers, and modify files. Only run scripts and AI proposals you understand and trust. Test new Automators with synthetic or disposable data before using them in a production workflow.
