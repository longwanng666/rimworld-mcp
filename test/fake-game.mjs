import net from 'node:net';

const port = Number(process.env.RIMWORLD_MCP_PORT || 47821);
const replies = {
  world_state: '第 5 天 9 时，温带森林，3 名殖民者，财富 1,842，食物约 2.4 天，电力盈余 120W，储电 0.6Wd，研究「电力」。注意：缺零部件。',
  colonists: '殖民者 1 人：\n- 阿明：健康 100%，心情 72%（良好），擅长 种植6，当前 空闲。',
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

server.listen(port, '127.0.0.1', () => {
  console.log(`fake game on ${port}`);
});
