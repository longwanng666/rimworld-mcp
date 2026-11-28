import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import net from 'node:net';
import { fileURLToPath } from 'node:url';
import path from 'node:path';
import { tools as definedTools } from '../bridge/definition.js';

process.env.RIMWORLD_MCP_PORT = '47831';
const { callTool, validateArguments } = await import('../bridge/client.js');
const here = path.dirname(fileURLToPath(import.meta.url));
const bridgeDir = path.resolve(here, '..', 'bridge');
const describe = JSON.parse(await readFile(path.join(bridgeDir, 'describe.json'), 'utf8'));
const port = 47831;

assert.equal(describe.tools.length, definedTools.length, 'describe.json 与 definition.js 工具数量不一致');
for (const tool of definedTools) {
  const mirror = describe.tools.find((item) => item.name === tool.name);
  assert.ok(mirror, `describe.json 缺少 ${tool.name}`);
  assert.deepEqual(mirror.inputSchema, tool.inputSchema, `${tool.name} schema 不一致`);
  assert.ok(tool.description.length < 120, `${tool.name} 描述过长`);
}

const replies = {
  world_state: '第 5 天 9 时，温带森林，3 名殖民者，财富 1,842，食物约 2.4 天，电力盈余 120W，储电 0.6Wd，研究「电力」。注意：缺零部件。',
  colonists: '殖民者 3 人：\n- 阿明：健康 100%，心情 72%（良好），擅长 种植6/建造5/采矿4，当前 采矿(120,95)。\n- 小春：健康 100%，心情 65%（一般），擅长 医疗5/烹饪4，当前 空闲。\n- 老周：健康 82%，心情 40%（一般），擅长 射击7/格斗5，当前 征召待命。',
  resources: '食物 42 营养（约 2.4 天）；医药 3；零部件 2；钢铁 160；木材 90；白银 540；布料 30；化合燃料 0。 紧缺：缺医药、缺零部件。',
  draft: '已征召 阿明 前往 (120,95)，直线约 18 格，当前状态：征召移动中。',
  designate: '提交成功：砍伐，区域 20 格，实际标记 4 棵树。',
  designations_of: '标记：砍伐 4 处：(120,95) (121,95) (122,95) (123,95)。',
  camera_jump: '镜头已跳到 (120,95)，只移动镜头，不改地图。'
};

const server = net.createServer((socket) => {
  let buffer = '';
  socket.setEncoding('utf8');
  socket.on('data', (chunk) => {
    buffer += chunk;
    let newline;
    while ((newline = buffer.indexOf('\n')) >= 0) {
      const line = buffer.slice(0, newline).trim();
      buffer = buffer.slice(newline + 1);
      if (!line) continue;
      const request = JSON.parse(line);
      const text = replies[request.tool] ?? `未知工具 ${request.tool}`;
      socket.write(`${JSON.stringify({ id: request.id, ok: true, text })}\n`);
    }
  });
});

await new Promise((resolve, reject) => {
  server.once('error', reject);
  server.listen(port, '127.0.0.1', resolve);
});

try {
  for (const [name, expected] of Object.entries(replies)) {
    const args = name === 'draft'
      ? { colonist: '阿明', x: 120, z: 95 }
      : name === 'designate'
        ? { action: 'chop', rect: { x1: 120, z1: 95, x2: 124, z2: 99 } }
        : name === 'designations_of'
          ? { rect: { x1: 120, z1: 95, x2: 124, z2: 99 } }
          : name === 'camera_jump'
            ? { x: 120, z: 95 }
            : {};
    const text = await callTool(name, args);
    assert.equal(text, expected, `${name} 文本不一致`);
    assert.ok(text.length < 500, `${name} 返回过长`);
  }

  assert.throws(
    () => validateArguments(definedTools.find((tool) => tool.name === 'draft'), { colonist: '阿明', x: '120', z: 95 }),
    /x 必须是整数/
  );
  await assert.rejects(() => callTool('map_dump', {}), /未知工具/);

  console.log('smoke: OK (schema mirror, 5 calls, validation, unknown tool)');
} finally {
  await new Promise((resolve) => server.close(resolve));
}
