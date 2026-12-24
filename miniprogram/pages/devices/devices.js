const { request } = require('../../utils/request');

const STATE = {
  ok: ['正常', '#22C55E'], warn: ['预警', '#F59E0B'], alarm: ['告警', '#EF4444'],
  offline: ['离线', '#6B7280'], disabled: ['停用', '#6B7280']
};

Page({
  data: { devices: [], abnormalCount: 0, loading: true, error: '' },

  onShow() { this.loadDevices(); },

  async loadDevices() {
    this.setData({ loading: true, error: '' });
    try {
      const list = await request({ url: '/api/devices/snapshots' });
      const devices = list.map(d => {
        const s = STATE[d.state] || [d.state, '#6B7280'];
        return {
          ...d,
          stateText: s[0],
          stateColor: s[1],
          latestText: d.latestValue === null ? '--' : d.latestValue
        };
      });
      this.setData({
        devices,
        abnormalCount: devices.filter(d => d.state === 'warn' || d.state === 'alarm').length
      });
    } catch (err) {
      this.setData({ error: err.message || '加载失败' });
    } finally {
      this.setData({ loading: false });
    }
  },

  onTapDevice(e) {
    const id = e.currentTarget.dataset.id;
    wx.navigateTo({ url: `/pages/device-detail/device-detail?id=${id}` });
  }
});
