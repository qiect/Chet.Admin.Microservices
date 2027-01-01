import test from 'node:test';
import assert from 'node:assert/strict';
import { promises as fs } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';

import {
  deriveNames,
  validatePascalName,
  validateGithubRepo,
  defaultGithubRepo,
} from '../src/names.js';
import { replaceContent, scanFiles } from '../src/fs.js';
import { findSlnx } from '../src/validate.js';

const TEST_DIR = path.dirname(fileURLToPath(import.meta.url));
const TOOL_DIR = path.resolve(TEST_DIR, '..');
const BIN = path.join(TOOL_DIR, 'bin.mjs');

function runCli(args, options = {}) {
  return spawnSync(process.execPath, [BIN, ...args], {
    encoding: 'utf8',
    env: { ...process.env, NO_COLOR: '1' },
    ...options,
  });
}

async function writeFiles(root, files) {
  for (const [rel, content] of Object.entries(files)) {
    const full = path.join(root, rel);
    await fs.mkdir(path.dirname(full), { recursive: true });
    await fs.writeFile(full, content, 'utf-8');
  }
}

const FIXTURE_FILES = {
  '.github/workflows/ci.yml':
    'run: dotnet restore Chet.Admin.Microservices.slnx\nrun: dotnet build -t chet-identity:ci\n',
  'Chet.Admin.Microservices.slnx':
    '<Solution><Project Path="services/identity/src/Chet.Admin.Identity.Api/Chet.Admin.Identity.Api.csproj" /></Solution>\n',
  LICENSE: 'MIT License\n\nCopyright (c) 2026 Chet\n',
  '.env.example':
    'JWT_ISSUER=Chet.Admin\nJWT_AUDIENCE=Chet.Admin.Services\nRABBITMQ_USER=chet\nRABBITMQ_PASSWORD=chet_dev_password\n',
  'docker-compose.yml': [
    'name: chet-admin-microservices',
    'Messaging__RabbitMq__UserName: ${RABBITMQ_USER:-chet}',
    'Messaging__RabbitMq__Password: ${RABBITMQ_PASSWORD:-chet_dev_password}',
    'container_name: chet-gateway',
    'networks:',
    '  - chet-network',
    '',
  ].join('\n'),
  'services/identity/src/Chet.Admin.Identity.Api/Chet.Admin.Identity.Api.csproj':
    '<Project><RootNamespace>Chet.Admin.Identity.Api</RootNamespace></Project>\n',
  'services/identity/src/Chet.Admin.Identity.Api/Program.cs':
    '// Chet.Admin.Identity.Api\nbuilder.Services.AddChetMessaging();\napp.MapChetEndpoints();\n',
  'services/identity/src/Chet.Admin.Identity.Api/appsettings.json':
    '{"Jwt":{"Issuer":"Chet.Admin","Audience":"Chet.Admin.Services"},"Messaging":{"RabbitMq":{"Exchange":"chet.events","DeadLetterExchange":"chet.events.dlx"}}}\n',
  'services/identity/tests/Chet.Admin.Identity.IntegrationTests/IdentityApiFactory.cs':
    'var db = $"chet-identity-tests-{Guid.NewGuid():N}.db";\n',
  'packages/building-blocks/src/Chet.Admin.BuildingBlocks.Infrastructure/Persistence/ChetDbContext.cs':
    'namespace Chet.Admin.BuildingBlocks.Infrastructure.Persistence;\npublic class ChetDbContext {}\n',
  'tools/verify-stack.ps1':
    '$solution = "Chet.Admin.Microservices.slnx"\n$tmp = "chet-verify-$runId"\n$text = "hello chet microservices"\n',
  'apps/admin-web/apps/web-antd/.env': 'VITE_APP_TITLE=Chet Admin\nVITE_APP_NAMESPACE=chet-admin\n',
  'apps/admin-web/apps/web-antd/public/logo.svg':
    '<svg aria-labelledby="chet-logo-title"><title id="chet-logo-title">Chet.Admin</title></svg>\n',
  'apps/admin-web/apps/web-antd/src/layouts/basic.vue':
    "const PROJECT_GITHUB_URL = 'https://github.com/qiect/Chet.Admin';\nconst PROJECT_DOC_URL = 'https://qiect.github.io/docs.chet.admin/';\n",
  'apps/admin-web/packages/@core/preferences/__tests__/__snapshots__/config.test.ts.snap':
    'exports[`config`] = `"companyName": "Chet Admin"`;\n',
  'apps/admin-web/pnpm-lock.yaml': 'lockfile mentions Chet.Admin and chet-admin but must not change\n',
  'services/identity/src/Chet.Admin.Identity.Api/logs/log-20261231.txt': 'Chet.Admin runtime log\n',
  'services/identity/src/Chet.Admin.Identity.Api/obj/generated.cs': '// Chet.Admin generated\n',
  'docs/guide.md':
    '# Chet.Admin.Microservices\n\n队列：`chet.{serviceName}.{EventType}`，如 `chet.notification.userregisteredintegrationevent`。\n共享 `ChetDbContext`，展示名 `Chet Admin`。\n',
  'node_modules/pkg/index.json': '{"name":"Chet.Admin"}\n',
  'bin/keep.md': 'Chet.Admin\n',
};

async function makeFixture() {
  const root = await fs.mkdtemp(path.join(os.tmpdir(), 'chet-rename-'));
  await writeFiles(root, FIXTURE_FILES);
  return root;
}

async function cleanup(root) {
  await fs.rm(root, { recursive: true, force: true });
}

// ─── 命名派生与校验 ──────────────────────────────────────────

test('deriveNames 派生所有命名风格并过滤无意义映射', () => {
  const names = deriveNames('MyApp.Admin', 'acme/MyApp.Admin');
  assert.equal(names.pascal, 'MyApp.Admin');
  assert.equal(names.display, 'MyApp Admin');
  assert.equal(names.kebab, 'myapp-admin');
  assert.equal(names.prefix, 'MyApp');
  assert.equal(names.prefixLower, 'myapp');
  assert.equal(names.githubUser, 'acme');
  assert.equal(names.github, 'acme/MyApp.Admin');
  assert.equal(names.replacements.every(([o, n]) => o !== n), true);
  assert.equal(names.replacements[0][0], 'qiect/Chet.Admin');

  const map = new Map(names.replacements.map(([o, n]) => [o, n]));
  assert.equal(map.get('Chet.Admin'), 'MyApp.Admin');
  assert.equal(map.get('Chet Admin'), 'MyApp Admin');
  assert.equal(map.get('Chet'), 'MyApp');
  assert.equal(map.get('chet'), 'myapp');
  assert.equal(map.get('chet-admin'), 'myapp-admin');
  assert.equal(map.get('qiect'), 'acme');
  assert.equal(map.get('qiect/Chet.Admin'), 'acme/MyApp.Admin');
});

test('deriveNames 支持单段名称', () => {
  const names = deriveNames('MyApp', 'acme/MyApp');
  assert.equal(names.display, 'MyApp');
  assert.equal(names.kebab, 'myapp');
  assert.equal(names.prefix, 'MyApp');
  assert.equal(names.prefixLower, 'myapp');
  assert.equal(names.replacements.find(([o]) => o === 'chet-admin')?.[1], 'myapp');
});

test('validatePascalName 接受合法名称并拒绝非法输入', () => {
  assert.deepEqual(validatePascalName(' MyApp.Admin '), { ok: true, value: 'MyApp.Admin' });
  assert.equal(validatePascalName('MyApp').ok, true);
  assert.equal(validatePascalName('').ok, false);
  assert.equal(validatePascalName('my app').ok, false);
  assert.equal(validatePascalName('1App').ok, false);
  assert.equal(validatePascalName('My-App').ok, false);
  assert.equal(validatePascalName('MyApp..Admin').ok, false);
  assert.equal(validatePascalName('Chet.Admin').ok, false);
});

test('validateGithubRepo 与默认仓库推导', () => {
  assert.equal(defaultGithubRepo('MyApp.Admin'), 'myapp/MyApp.Admin');
  assert.equal(validateGithubRepo('acme/MyApp.Admin').ok, true);
  assert.equal(validateGithubRepo('').ok, false);
  assert.equal(validateGithubRepo('acme').ok, false);
  assert.equal(validateGithubRepo('a/b/c').ok, false);
  assert.equal(validateGithubRepo('acme/.hidden').ok, false);
});

// ─── 单遍替换 ────────────────────────────────────────────────

test('replaceContent 单遍替换，不二次替换新名称中的片段', () => {
  const res = replaceContent('Chet.Admin.Chet.Admin', [['Chet.Admin', 'Chet.Admin.Admin']]);
  assert.equal(res.content, 'Chet.Admin.Admin.Chet.Admin.Admin');
  assert.equal(res.matchCount, 2);
});

test('replaceContent 长 token 优先且忽略相同的映射', () => {
  const res = replaceContent('Chet.Admin and Chet', [
    ['Chet', 'X'],
    ['Chet.Admin', 'Y'],
    ['Same', 'Same'],
  ]);
  assert.equal(res.content, 'Y and X');
  assert.equal(res.matchCount, 2);
  const noop = replaceContent('Same', [['Same', 'Same']]);
  assert.equal(noop.changed, false);
});

test('replaceContent 处理微服务版各类命名 token', () => {
  const names = deriveNames('MyApp.Admin', 'acme/MyApp.Admin');
  const input = [
    'Chet.Admin.Services',
    'Chet Admin',
    'ChetDbContext',
    'MapChetEndpoints',
    'chet.events.dlx',
    'chet_dev_password',
    'chet-admin-microservices',
    'chet-verify-',
    'qiect/Chet.Admin',
  ].join('|');
  const res = replaceContent(input, names.replacements);
  assert.equal(
    res.content,
    [
      'MyApp.Admin.Services',
      'MyApp Admin',
      'MyAppDbContext',
      'MapMyAppEndpoints',
      'myapp.events.dlx',
      'myapp_dev_password',
      'myapp-admin-microservices',
      'myapp-verify-',
      'acme/MyApp.Admin',
    ].join('|'),
  );
});

test('findSlnx 在不存在时返回 null（回归修复）', async () => {
  const empty = await fs.mkdtemp(path.join(os.tmpdir(), 'chet-rename-empty-'));
  try {
    assert.equal(await findSlnx(empty), null);
  } finally {
    await cleanup(empty);
  }
});

test('scanFiles 支持 skipPaths 跳过指定目录（工具自身目录）', async () => {
  const root = await makeFixture();
  try {
    const skip = path.join(root, 'services');
    const files = await scanFiles(root, { skipPaths: [skip] });
    assert.equal(files.some((f) => f.startsWith(skip + path.sep)), false);
    assert.equal(files.some((f) => f.endsWith(path.join('tools', 'verify-stack.ps1'))), true);
  } finally {
    await cleanup(root);
  }
});

// ─── 端到端 ──────────────────────────────────────────────────

test('dry-run 只预览不修改文件，且展示完整相对路径', async () => {
  const root = await makeFixture();
  try {
    const res = runCli(['--dry-run', '--name', 'MyApp.Admin', '--github', 'acme/MyApp.Admin', '--root', root]);
    assert.equal(res.status, 0, res.stderr + res.stdout);
    assert.match(res.stdout, /\[DRY RUN\]/);
    assert.match(res.stdout, /Chet\.Admin\.Microservices\.slnx/);
    assert.match(res.stdout, /services\/identity\/src\/Chet\.Admin\.Identity\.Api/);
    assert.match(res.stdout, /tools\/verify-stack\.ps1/);
    assert.match(res.stdout, /不会执行任何写操作/);

    // 未写入任何内容，也未重命名
    const pkg = await fs.readFile(path.join(root, 'apps/admin-web/apps/web-antd/.env'), 'utf-8');
    assert.match(pkg, /chet-admin/);
    await fs.access(path.join(root, 'Chet.Admin.Microservices.slnx'));
  } finally {
    await cleanup(root);
  }
});

test('端到端执行：内容、文件与文件夹全部完成重命名', async () => {
  const root = await makeFixture();
  try {
    const res = runCli(['--name', 'MyApp.Admin', '--github', 'acme/MyApp.Admin', '--root', root, '--no-build', '--yes']);
    assert.equal(res.status, 0, res.stderr + res.stdout);
    assert.match(res.stdout, /完成！新项目已就绪：MyApp\.Admin/);
    assert.match(res.stdout, /已跳过编译校验/);

    const read = (rel) => fs.readFile(path.join(root, rel), 'utf-8');

    const ci = await read('.github/workflows/ci.yml');
    assert.match(ci, /MyApp\.Admin\.Microservices\.slnx/);
    assert.match(ci, /myapp-identity:ci/);

    const slnx = await read('MyApp.Admin.Microservices.slnx');
    assert.match(slnx, /services\/identity\/src\/MyApp\.Admin\.Identity\.Api\/MyApp\.Admin\.Identity\.Api\.csproj/);

    const csproj = await read('services/identity/src/MyApp.Admin.Identity.Api/MyApp.Admin.Identity.Api.csproj');
    assert.match(csproj, /<RootNamespace>MyApp\.Admin\.Identity\.Api<\/RootNamespace>/);

    const program = await read('services/identity/src/MyApp.Admin.Identity.Api/Program.cs');
    assert.match(program, /\/\/ MyApp\.Admin\.Identity\.Api/);
    assert.match(program, /AddMyAppMessaging/);
    assert.match(program, /MapMyAppEndpoints/);

    const appsettings = JSON.parse(await read('services/identity/src/MyApp.Admin.Identity.Api/appsettings.json'));
    assert.equal(appsettings.Jwt.Issuer, 'MyApp.Admin');
    assert.equal(appsettings.Jwt.Audience, 'MyApp.Admin.Services');
    assert.equal(appsettings.Messaging.RabbitMq.Exchange, 'myapp.events');
    assert.equal(appsettings.Messaging.RabbitMq.DeadLetterExchange, 'myapp.events.dlx');

    const factory = await read('services/identity/tests/MyApp.Admin.Identity.IntegrationTests/IdentityApiFactory.cs');
    assert.match(factory, /myapp-identity-tests-/);

    const dbContext = await read(
      'packages/building-blocks/src/MyApp.Admin.BuildingBlocks.Infrastructure/Persistence/MyAppDbContext.cs',
    );
    assert.match(dbContext, /namespace MyApp\.Admin\.BuildingBlocks\.Infrastructure\.Persistence;/);
    assert.match(dbContext, /public class MyAppDbContext/);

    const verify = await read('tools/verify-stack.ps1');
    assert.match(verify, /MyApp\.Admin\.Microservices\.slnx/);
    assert.match(verify, /myapp-verify-/);
    assert.match(verify, /hello myapp microservices/);

    const env = await read('apps/admin-web/apps/web-antd/.env');
    assert.match(env, /VITE_APP_TITLE=MyApp Admin/);
    assert.match(env, /VITE_APP_NAMESPACE=myapp-admin/);

    const logo = await read('apps/admin-web/apps/web-antd/public/logo.svg');
    assert.match(logo, /id="myapp-logo-title"/);
    assert.match(logo, /<title id="myapp-logo-title">MyApp\.Admin<\/title>/);

    const basicVue = await read('apps/admin-web/apps/web-antd/src/layouts/basic.vue');
    assert.match(basicVue, /https:\/\/github\.com\/acme\/MyApp\.Admin/);
    assert.match(basicVue, /https:\/\/acme\.github\.io\/docs\.myapp\.admin\//);

    const snap = await read('apps/admin-web/packages/@core/preferences/__tests__/__snapshots__/config.test.ts.snap');
    assert.match(snap, /"MyApp Admin"/);

    const license = await read('LICENSE');
    assert.match(license, /Copyright \(c\) 2026 MyApp/);

    const envExample = await read('.env.example');
    assert.match(envExample, /JWT_ISSUER=MyApp\.Admin/);
    assert.match(envExample, /JWT_AUDIENCE=MyApp\.Admin\.Services/);
    assert.match(envExample, /RABBITMQ_USER=myapp/);
    assert.match(envExample, /RABBITMQ_PASSWORD=myapp_dev_password/);

    const compose = await read('docker-compose.yml');
    assert.match(compose, /name: myapp-admin-microservices/);
    assert.match(compose, /container_name: myapp-gateway/);
    assert.match(compose, /RABBITMQ_USER:-myapp\}/);
    assert.match(compose, /RABBITMQ_PASSWORD:-myapp_dev_password\}/);
    assert.match(compose, /- myapp-network/);

    const doc = await read('docs/guide.md');
    assert.match(doc, /# MyApp\.Admin\.Microservices/);
    assert.match(doc, /`myapp\.\{serviceName\}\.\{EventType\}`/);
    assert.match(doc, /myapp\.notification\.userregisteredintegrationevent/);
    assert.match(doc, /MyAppDbContext/);
    assert.match(doc, /MyApp Admin/);

    // 跳过目录与锁文件保持不变
    assert.match(await read('node_modules/pkg/index.json'), /Chet\.Admin/);
    assert.match(await read('bin/keep.md'), /Chet\.Admin/);
    assert.match(await read('services/identity/src/MyApp.Admin.Identity.Api/obj/generated.cs'), /Chet\.Admin/);
    assert.match(await read('services/identity/src/MyApp.Admin.Identity.Api/logs/log-20261231.txt'), /Chet\.Admin/);
    assert.match(await read('apps/admin-web/pnpm-lock.yaml'), /Chet\.Admin/);
    assert.match(await read('apps/admin-web/pnpm-lock.yaml'), /chet-admin/);

    // 旧路径已不存在
    await assert.rejects(fs.access(path.join(root, 'Chet.Admin.Microservices.slnx')));
    await assert.rejects(fs.access(path.join(root, 'services/identity/src/Chet.Admin.Identity.Api')));
    await assert.rejects(fs.access(path.join(root, 'services/identity/tests/Chet.Admin.Identity.IntegrationTests')));
    await assert.rejects(
      fs.access(path.join(root, 'packages/building-blocks/src/Chet.Admin.BuildingBlocks.Infrastructure')),
    );
    await assert.rejects(
      fs.access(
        path.join(
          root,
          'packages/building-blocks/src/MyApp.Admin.BuildingBlocks.Infrastructure/Persistence/ChetDbContext.cs',
        ),
      ),
    );

    // 重复执行不会产生误伤
    const second = runCli(['--name', 'MyApp.Admin', '--github', 'acme/MyApp.Admin', '--root', root, '--no-build', '--yes']);
    assert.equal(second.status, 0, second.stderr + second.stdout);
    assert.match(second.stdout, /未发现需要替换的内容/);
  } finally {
    await cleanup(root);
  }
});

test('参数校验与帮助信息', () => {
  const help = runCli(['--help']);
  assert.equal(help.status, 0);
  assert.match(help.stdout, /--dry-run/);
  assert.match(help.stdout, /--no-build/);
  assert.match(help.stdout, /tools\/rename\/bin\.mjs/);
  assert.match(help.stdout, /示例/);

  const version = runCli(['--version']);
  assert.equal(version.status, 0);
  assert.match(version.stdout.trim(), /^\d+\.\d+\.\d+$/);

  const unknown = runCli(['--bogus']);
  assert.equal(unknown.status, 1);
  assert.match(unknown.stdout, /未知参数: --bogus/);

  const missingValue = runCli(['--name']);
  assert.equal(missingValue.status, 1);
  assert.match(missingValue.stdout, /--name 缺少参数值/);

  const invalidName = runCli(['--name', 'bad-name', '--dry-run']);
  assert.equal(invalidName.status, 1);
  assert.match(invalidName.stdout, /格式不合法/);

  const sameName = runCli(['--name', 'Chet.Admin', '--dry-run']);
  assert.equal(sameName.status, 1);
  assert.match(sameName.stdout, /与原项目名相同/);

  const noTty = runCli([], { input: '' });
  assert.equal(noTty.status, 1);
  assert.match(noTty.stdout, /交互模式需要在终端中运行/);

  const missingRoot = runCli(['--name', 'MyApp.Admin', '--root', path.join(os.tmpdir(), 'chet-rename-not-exist-xyz'), '--dry-run']);
  assert.equal(missingRoot.status, 1);
  assert.match(missingRoot.stdout, /项目目录不存在/);
});

test('工作区有未提交更改时默认中止，dry-run 不受影响，--force 可继续', async (t) => {
  const gitCheck = spawnSync('git', ['--version'], { encoding: 'utf8' });
  if (gitCheck.status !== 0) {
    t.skip('当前环境没有 git');
    return;
  }

  const root = await makeFixture();
  try {
    const git = (args) => spawnSync('git', args, { cwd: root, encoding: 'utf8' });
    assert.equal(git(['init']).status, 0);
    assert.equal(git(['config', 'user.email', 'test@example.com']).status, 0);
    assert.equal(git(['config', 'user.name', 'Test']).status, 0);
    assert.equal(git(['add', '-A']).status, 0);
    assert.equal(git(['commit', '-m', 'init']).status, 0);

    // 修改一个已跟踪文件
    await fs.writeFile(path.join(root, 'docs/guide.md'), '# Chet.Admin modified\n', 'utf-8');

    const blocked = runCli(['--name', 'MyApp.Admin', '--root', root, '--no-build', '--yes']);
    assert.equal(blocked.status, 1);
    assert.match(blocked.stdout, /未提交更改/);
    assert.match(blocked.stdout, /已中止/);
    // 未做任何修改
    assert.match(await fs.readFile(path.join(root, 'docs/guide.md'), 'utf-8'), /modified/);
    await fs.access(path.join(root, 'Chet.Admin.Microservices.slnx'));

    // dry-run 只读，即使工作区脏也能预览
    const dry = runCli(['--name', 'MyApp.Admin', '--root', root, '--dry-run']);
    assert.equal(dry.status, 0, dry.stderr + dry.stdout);
    assert.match(dry.stdout, /\[DRY RUN\]/);

    // --force 强制继续
    const forced = runCli(['--name', 'MyApp.Admin', '--root', root, '--no-build', '--yes', '--force']);
    assert.equal(forced.status, 0, forced.stderr + forced.stdout);
    await fs.access(path.join(root, 'MyApp.Admin.Microservices.slnx'));
  } finally {
    await cleanup(root);
  }
});

test('编译失败时返回非零退出码并提示回滚方式', async (t) => {
  const dotnetCheck = spawnSync('dotnet', ['--version'], { encoding: 'utf8' });
  if (dotnetCheck.status !== 0) {
    t.skip('当前环境没有 dotnet');
    return;
  }
  const gitOk = spawnSync('git', ['--version'], { encoding: 'utf8' }).status === 0;
  if (!gitOk) {
    t.skip('当前环境没有 git');
    return;
  }

  const root = await makeFixture();
  try {
    // 让 slnx 引用一个不存在的项目，确保 dotnet build 失败
    await fs.writeFile(
      path.join(root, 'Chet.Admin.Microservices.slnx'),
      '<Solution><Project Path="Chet.Admin.Missing.csproj" /></Solution>\n',
      'utf-8',
    );
    const git = (args) => spawnSync('git', args, { cwd: root, encoding: 'utf8' });
    assert.equal(git(['init']).status, 0);
    assert.equal(git(['config', 'user.email', 'test@example.com']).status, 0);
    assert.equal(git(['config', 'user.name', 'Test']).status, 0);
    assert.equal(git(['add', '-A']).status, 0);
    assert.equal(git(['commit', '-m', 'init']).status, 0);

    const res = runCli(['--name', 'MyApp.Admin', '--root', root, '--yes']);
    assert.equal(res.status, 1, res.stderr + res.stdout);
    assert.match(res.stdout, /重命名未完全成功：编译校验失败/);
    assert.match(res.stdout, /git reset --hard HEAD && git clean -fd/);
    await fs.access(path.join(root, 'MyApp.Admin.Microservices.slnx'));
  } finally {
    await cleanup(root);
  }
});
