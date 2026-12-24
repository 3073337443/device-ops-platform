const { request } = require('../../utils/request');

const STATE = {
  ok: ['正常', '#22C55E'], warn: ['预警', '#F59E0B'], alarm: ['告警', '#EF4444'],
  offline: ['离线', '#6B7280'], disabled: ['停用', '#6B7280']
};

function statusText(status) {
  return ['待执行', '已下发', '已完成', '失败'][status] || '未知';
}

function deviceState(device, value) {
  if (!device.isEnabled) return 'disabled';
  if (value === null || value === undefined) return 'offline';
  if (device.criticalThreshold !== null && value >= device.criticalThreshold) return 'alarm';
  if (device.warningThreshold !== null && value >= device.warningThreshold) return 'warn';
  return 'ok';
}

Page({
  data: {
    id: null, device: null, telemetry: [], commands: [],
    latestText: '--', stateText: '', stateColor: '#6B7280', loading: true, error: ''
  },

  onLoad(options) {
    this.setData({ id: options.id });
    this.loadDetail();
  },

  async loadDetail() {
    this.setData({ loading: true, error: '' });
    try {
      const [device, telemetryPage, commandPage] = await Promise.all([
        request({ url: `/api/devices/${this.data.id}` }),
        request({ url: `/api/devices/${this.data.id}/telemetry?page=1&pageSize=5` }),
        request({ url: `/api/commands?deviceId=${this.data.id}&page=1&pageSize=5` })
      ]);
      const latest = telemetryPage.items[0] || null;
      const s = STATE[deviceState(device, latest ? latest.value : null)];
      this.setData({
        device,
        telemetry: telemetryPage.items,
        commands: (commandPage.commands || []).map(c => ({ ...c, statusText: statusText(c.status) })),
        latestText: latest ? latest.value : '--',
        stateText: s[0],
        stateColor: s[1]
      });
    } catch (err) {
      this.setData({ error: err.message || '加载失败' });
    } finally {
      this.setData({ loading: false });
    }
  },

  async onSendCommand(e) {
    const { type, payload } = e.currentTarget.dataset;
    wx.showLoading({ title: '下发中' });
    try {
      const command = await request({
        url: '/api/commands', method: 'POST',
        data: { deviceId: Number(this.data.id), type, payload }
      });
      wx.showToast({ title: `已下发 #${command.id}`, icon: 'success' });
      setTimeout(() => this.loadDetail(), 3000);
    } catch (err) {
      wx.showToast({ title: err.message || '下发失败', icon: 'none' });
    } finally {
      wx.hideLoading();
    }
  },

  onRefresh() { this.loadDetail(); }
});
