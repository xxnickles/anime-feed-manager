const { execFileSync } = require('child_process');
const fs = require('fs');
const path = require('path');
const { default: checkbox } = require('@inquirer/checkbox');

const libmanPath = path.join(__dirname, 'libman.json');

function readLibraries() {
    const { libraries = [] } = JSON.parse(fs.readFileSync(libmanPath, 'utf8'));
    return libraries.map(({ library }) => {
        const at = library.lastIndexOf('@');
        return { name: library.slice(0, at), current: library.slice(at + 1) };
    });
}

const compareStable = (a, b) => a.localeCompare(b, 'en', { numeric: true });

function isNewer(stable, current) {
    const [base, prerelease] = current.split(/-(.*)/);
    const order = compareStable(stable, base);
    return order > 0 || (order === 0 && prerelease !== undefined);
}

// Highest stable version, not the `latest` tag: htmx tags 2.x as latest and 4.x as next.
async function findNewest(name) {
    const response = await fetch(`https://registry.npmjs.org/${name.replace('/', '%2F')}`, {
        headers: { Accept: 'application/vnd.npm.install-v1+json' },
        signal: AbortSignal.timeout(30_000)
    });
    if (!response.ok) throw new Error(`npm registry answered ${response.status}`);

    const { versions } = await response.json();
    return Object.values(versions)
        .filter(v => /^\d+\.\d+\.\d+$/.test(v.version) && !v.deprecated)
        .map(v => v.version)
        .sort(compareStable)
        .at(-1);
}

async function check(library) {
    try {
        return { ...library, newest: await findNewest(library.name) };
    } catch (error) {
        return { ...library, error: error.message };
    }
}

function update({ name, newest }) {
    try {
        execFileSync('libman', ['update', name, '--to', newest], { cwd: __dirname, stdio: 'inherit' });
    } catch (error) {
        console.error(`❌ ${error.message}`);
    }
    // libman exits 0 on failure, so the manifest is the only reliable result.
    return readLibraries().some(l => l.name === name && l.current === newest);
}

async function main() {
    console.log('📚 Checking the libraries in libman.json...\n');
    const libraries = await Promise.all(readLibraries().map(check));

    const failed = libraries.filter(l => l.error);
    const updatable = libraries.filter(l => l.newest && isNewer(l.newest, l.current));
    const upToDate = libraries.filter(l => !failed.includes(l) && !updatable.includes(l));

    upToDate.forEach(l => console.log(`✓ ${l.name} ${l.current} is up to date`));
    failed.forEach(l => console.error(`❌ ${l.name}: ${l.error}`));
    if (failed.length > 0) process.exitCode = 1;
    if (updatable.length === 0) return;

    console.log('');
    const selected = await checkbox({
        message: 'Libraries to update',
        choices: updatable.map(l => {
            const major = l.newest.split('.')[0] !== l.current.split('.')[0];
            return { name: `${l.name}  ${l.current} → ${l.newest}${major ? '  ⚠ major' : ''}`, value: l, short: l.name };
        })
    });

    const results = selected.map(l => ({ ...l, ok: update(l) }));

    console.log('');
    results.forEach(l => console.log(`${l.ok ? '📦' : '❌'} ${l.name} ${l.current} → ${l.newest}${l.ok ? '' : ' failed'}`));
    if (results.some(l => !l.ok)) process.exitCode = 1;
}

main().catch(error => {
    // Ctrl+C at the prompt
    if (error.name === 'ExitPromptError') return;
    console.error(`❌ ${error.message}`);
    process.exitCode = 1;
});
