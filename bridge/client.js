import net from 'node:net';
import { tools } from './definition.js';

const HOST = '127.0.0.1';
const PORT = Number(process.env.RIMWORLD_MCP_PORT || 47821);
const GAME_TIMEOUT_MS = Number(process.env.RIMWORLD_MCP_TIMEOUT_MS || 12000);
const MAX_REPLY_BYTES = 1024 * 1024;

export function toolByName(name) {
  return tools.find((tool) => tool.name === name);
}

export function validateArguments(tool, args) {
  const schema = tool.inputSchema;
  const value = args ?? {};
  if (typeof value !== 'object' || Array.isArray(value)) {
    throw new Error('arguments 必须是对象');
  }
  for (const key of schema.required ?? []) {
    if (value[key] === undefined || value[key] === null) {
      throw new Error(`缺少参数 ${key}`);
    }
  }
  for (const [key, spec] of Object.entries(schema.properties ?? {})) {
    if (value[key] === undefined) continue;
    if (spec.type === 'integer' && !Number.isInteger(value[key])) {
      throw new Error(`${key} 必须是整数`);
    }
    if (spec.type === 'string' && typeof value[key] !== 'string') {
      throw new Error(`${key} 必须是字符串`);
    }
    if (spec.type === 'boolean' && typeof value[key] !== 'boolean') {
      throw new Error(`${key} 必须是布尔值`);
    }
  }
  return value;
}

export function requestGame(tool, args) {
  return new Promise((resolve, reject) => {
    const socket = net.createConnection({ host: HOST, port: PORT });
    let buffer = '';
    let settled = false;
    let size = 0;

    const finish = (error, value) => {
      if (settled) return;
      settled = true;
      socket.destroy();
      if (error) reject(error);
      else resolve(value);
    };

    socket.setEncoding('utf8');
    socket.setTimeout(GAME_TIMEOUT_MS);
    socket.on('connect', () => {
      socket.write(`${JSON.stringify({ id: String(Date.now()), tool, args })}\n`);
    });
    socket.on('data', (chunk) => {
      size += Buffer.byteLength(chunk, 'utf8');
      if (size > MAX_REPLY_BYTES) {
        finish(new Error('游戏返回过大'));
        return;
      }
      buffer += chunk;
      const newline = buffer.indexOf('\n');
      if (newline < 0) return;
      const line = buffer.slice(0, newline).trim();
      if (!line) return;
      let reply;
      try {
        reply = JSON.parse(line);
      } catch {
        finish(new Error('游戏返回了非 JSON 文本'));
        return;
      }
      if (reply.ok !== true) {
        finish(new Error(reply.error || '游戏端执行失败'));
        return;
      }
      finish(null, String(reply.text ?? ''));
    });
    socket.on('timeout', () => {
      finish(new Error('游戏主线程超时未响应（可能正在加载或卡顿）'));
    });
    socket.on('error', (error) => {
      if (error.code === 'ECONNREFUSED') {
        finish(new Error('连接不到游戏：请先启动 RimWorld 并进入殖民地，确认 mod 已启用'));
      } else {
        finish(new Error(`连接游戏失败：${error.code || error.message}`));
      }
    });
    socket.on('close', () => {
      if (!settled) finish(new Error('游戏端提前断开连接'));
    });
  });
}

export async function callTool(name, args) {
  const tool = toolByName(name);
  if (!tool) {
    throw new Error(`未知工具：${name}`);
  }
  const validated = validateArguments(tool, args);
  return requestGame(name, validated);
}
