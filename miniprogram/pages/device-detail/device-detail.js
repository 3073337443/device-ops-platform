const { request } = require('../../utils/request');

function statusText(status) {
  return ['待执行', '已下发', '已完成', '失败'][status] || '未知';
}

Page({
  data: { id: null, device: null, telemetry: [], commands: [], loading: true, error: '' },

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
      this.setData({
        device,
        telemetry: telemetryPage.items,
        commands: (commandPage.commands || []).map(c => ({ ...c, statusText: statusText(c.status) }))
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
        url: '/api/commands',
        method: 'POST',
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

  onRefresh() {
    this.loadDetail();
  }
});
