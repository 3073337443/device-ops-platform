const { request } = require('../../utils/request');
const STATE = {
  ok: ['正常', '#22C55E'], warn: ['预警', '#F59E0B'], alarm: ['告警', '#EF4444'],
  offline: ['离线', '#6B7280'], disabled: ['停用', '#6B7280']
};
Page({
  data: { summary: null, devices: [], loading: true, error: '' },
  onShow() { this.load(); },
  async load() {
    this.setData({ loading: true, error: '' });
    try {
      const [summary, devices] = await Promise.all([
        request({ url: '/api/dashboard/summary' }),
        request({ url: '/api/devices/snapshots' })
      ]);
      this.setData({
        summary,
        devices: devices.map(d => {
          const s = STATE[d.state] || [d.state, '#6B7280'];
          return { ...d, stateText: s[0], stateColor: s[1] };
        })
      });
    } catch (err) {
      this.setData({ error: err.message || '加载失败' });
    } finally {
      this.setData({ loading: false });
    }
  }
});
