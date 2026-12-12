'use strict';

const vscode = require('vscode');
const childProcess = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');

let diagnostics;
let output;

function activate(context) {
    diagnostics = vscode.languages.createDiagnosticCollection('basicode');
    output = vscode.window.createOutputChannel('BASICODE');
    context.subscriptions.push(diagnostics, output);

    context.subscriptions.push(
        vscode.commands.registerCommand('basiCode4.runFile', runActiveFile),
        vscode.commands.registerCommand('basiCode4.bundleFile', bundleActiveFile),
        vscode.commands.registerCommand('basiCode4.checkFile', async () => {
            const document = activeDocument();
            if (document) {
                await checkDocument(document, true);
                output.show(true);
            }
        }));

    context.subscriptions.push(vscode.workspace.onDidSaveTextDocument(async (document) => {
        if (document.languageId !== 'basicode') {
            return;
        }

        const enabled = vscode.workspace.getConfiguration('basiCode4', document.uri).get('checkOnSave', true);
        if (enabled) {
            await checkDocument(document, false);
        }
    }));

    context.subscriptions.push(vscode.workspace.onWillSaveTextDocument((event) => {
        const document = event.document;
        if (document.languageId !== 'basicode') {
            return;
        }

        const enabled = vscode.workspace.getConfiguration('basiCode4', document.uri).get('formatOnSave', true);
        if (!enabled) {
            return;
        }

        event.waitUntil(formatDocument(document));
    }));

    context.subscriptions.push(vscode.workspace.onDidCloseTextDocument((document) => {
        if (document.languageId === 'basicode') {
            diagnostics.delete(document.uri);
        }
    }));

    context.subscriptions.push(vscode.debug.registerDebugConfigurationProvider('basicode', {
        resolveDebugConfiguration(_folder, configuration) {
            if (!configuration.type) {
                configuration.type = 'basicode';
                configuration.request = 'launch';
                configuration.name = 'Run BASICODE program';
            }

            if (!configuration.program) {
                configuration.program = '${file}';
            }

            return configuration;
        }
    }));

    context.subscriptions.push(vscode.debug.registerDebugAdapterDescriptorFactory('basicode', {
        createDebugAdapterDescriptor() {
            const spec = cliSpec(['debug']);
            return new vscode.DebugAdapterExecutable(spec.command, spec.args);
        }
    }));
}

function deactivate() {
    if (diagnostics) {
        diagnostics.dispose();
    }
}

function activeDocument() {
    const editor = vscode.window.activeTextEditor;
    if (!editor || editor.document.languageId !== 'basicode') {
        vscode.window.showWarningMessage('Open a BASICODE file first.');
        return undefined;
    }

    return editor.document;
}

async function runActiveFile() {
    const document = activeDocument();
    if (!document) {
        return;
    }

    if (document.isDirty) {
        await document.save();
    }

    const spec = cliSpec(['run', document.uri.fsPath]);
    const command = [spec.command, ...spec.args].map(shellQuote).join(' ');
    const terminal = vscode.window.createTerminal({ name: 'BASICODE', cwd: path.dirname(document.uri.fsPath) });
    terminal.show();
    terminal.sendText(command, true);
}

async function bundleActiveFile() {
    const document = activeDocument();
    if (!document) {
        return;
    }

    if (document.isDirty) {
        await document.save();
    }

    const args = ['bundle', document.uri.fsPath];
    const runtime = String(
        vscode.workspace.getConfiguration('basiCode4', document.uri).get('runtimePath', '')).trim();
    if (runtime) {
        args.push('--runtime', runtime);
    }

    const result = await runCli(args);
    if (result.code !== 0) {
        reportCliFailure('bundle', result);
        return;
    }

    const message = result.stdout.trim() || 'Runnable file created.';
    const match = / into (.+?) \(\d+ bytes\)$/.exec(message);
    const action = match
        ? await vscode.window.showInformationMessage(message, 'Reveal')
        : await vscode.window.showInformationMessage(message);
    if (action === 'Reveal' && match) {
        await vscode.commands.executeCommand('revealFileInOS', vscode.Uri.file(match[1]));
    }
}

async function formatDocument(document) {
    const text = document.getText();
    const result = await withTempFile(text, (file) => runCli(['format', file, '--eol', 'crlf']));
    if (result.code !== 0) {
        reportCliFailure('format', result);
        return [];
    }

    if (result.stdout === text) {
        return [];
    }

    const fullRange = new vscode.Range(document.positionAt(0), document.positionAt(text.length));
    return [vscode.TextEdit.replace(fullRange, result.stdout)];
}

async function checkDocument(document, showOutput) {
    const result = await withTempFile(document.getText(), (file) => runCli(['check', file, '--json']));
    if (result.code !== 0 && result.code !== 1) {
        reportCliFailure('check', result);
        return;
    }

    let parsed;
    try {
        parsed = JSON.parse(result.stdout || '[]');
    } catch (error) {
        output.appendLine(`Could not parse checker output: ${error}`);
        output.appendLine(result.stdout);
        return;
    }

    const lineMap = physicalLineMap(document);
    const items = parsed.map((item) => {
        const physical = lineMap.get(item.line) || Math.max(0, (item.line || 1) - 1);
        const column = Math.max(0, (item.column || 1) - 1);
        const range = new vscode.Range(physical, column, physical, Number.MAX_SAFE_INTEGER);
        const diagnostic = new vscode.Diagnostic(
            range,
            `${item.code}: ${item.message}`,
            item.severity === 'error' ? vscode.DiagnosticSeverity.Error : vscode.DiagnosticSeverity.Warning);
        diagnostic.source = 'BASICODE';
        diagnostic.code = item.code;
        return diagnostic;
    });

    diagnostics.set(document.uri, items);
    if (showOutput) {
        output.appendLine(items.length === 0
            ? `${path.basename(document.uri.fsPath)}: valid BASICODE-3`
            : `${path.basename(document.uri.fsPath)}: ${items.length} diagnostic(s)`);
    }
}

function physicalLineMap(document) {
    const map = new Map();
    for (let line = 0; line < document.lineCount; line++) {
        const match = /^\s*(\d+)/.exec(document.lineAt(line).text);
        if (match) {
            map.set(Number(match[1]), line);
        }
    }

    return map;
}

function perUserInstalls() {
    if (process.platform === 'win32') {
        return process.env.LOCALAPPDATA
            ? [path.join(process.env.LOCALAPPDATA, 'BasiCode4', 'basicode.exe')]
            : [];
    }

    if (process.platform === 'darwin') {
        return [path.join(os.homedir(), 'Library', 'Application Support', 'BasiCode4', 'basicode')];
    }

    const share = process.env.XDG_DATA_HOME || path.join(os.homedir(), '.local', 'share');
    return [path.join(share, 'BasiCode4', 'basicode')];
}

/** The CLI setting, BASICODE_CLI, the per-user install, then `basicode` on PATH. */
function resolveCli() {
    const configured = String(
        vscode.workspace.getConfiguration('basiCode4').get('cliPath', '')).trim();
    if (configured) {
        return configured;
    }

    if (process.env.BASICODE_CLI) {
        return process.env.BASICODE_CLI;
    }

    const installed = perUserInstalls().find((candidate) => fs.existsSync(candidate));
    return installed || 'basicode';
}

function cliSpec(extraArgs) {
    let configured = String(resolveCli()).trim();
    if (configured.length > 1 && configured.startsWith('"') && configured.endsWith('"')) {
        configured = configured.slice(1, -1);
    }

    // A configured setting may be a command line such as "dotnet path/basicode.dll", but a resolved
    // install path may itself contain spaces (`~/Library/Application Support/BasiCode4`), so only
    // split when the whole value is not an existing file.
    let command = configured || 'basicode';
    const prefix = [];
    if (configured.includes(' ') && !fs.existsSync(configured)) {
        const parts = configured.split(/\s+/).filter(Boolean);
        command = parts.shift();
        prefix.push(...parts);
    }

    if (command.toLowerCase().endsWith('.dll')) {
        prefix.unshift(command);
        command = 'dotnet';
    }

    return { command, args: [...prefix, ...extraArgs] };
}

function runCli(extraArgs) {
    return new Promise((resolve) => {
        const spec = cliSpec(extraArgs);
        let stdout = '';
        let stderr = '';
        let child;
        try {
            child = childProcess.spawn(spec.command, spec.args, { windowsHide: true });
        } catch (error) {
            resolve({ code: -1, stdout: '', stderr: String(error) });
            return;
        }

        child.stdout.on('data', (chunk) => { stdout += chunk.toString(); });
        child.stderr.on('data', (chunk) => { stderr += chunk.toString(); });
        child.on('error', (error) => { stderr += String(error); });
        child.on('close', (code) => resolve({ code: code === null ? -1 : code, stdout, stderr }));
    });
}

async function withTempFile(text, action) {
    const directory = await fs.promises.mkdtemp(path.join(os.tmpdir(), 'basicode-'));
    const file = path.join(directory, 'program.bas');
    try {
        await fs.promises.writeFile(file, text, 'utf8');
        return await action(file);
    } finally {
        await fs.promises.rm(directory, { recursive: true, force: true });
    }
}

function reportCliFailure(command, result) {
    output.appendLine(`basicode ${command} failed (exit ${result.code})`);
    if (result.stderr) {
        output.appendLine(result.stderr.trimEnd());
    }

    output.show(true);
}

function shellQuote(value) {
    if (process.platform === 'win32') {
        return `"${String(value).replace(/"/g, '""')}"`;
    }

    return `'${String(value).replace(/'/g, `'\\''`)}'`;
}

module.exports = { activate, deactivate };
