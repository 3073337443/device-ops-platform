const { request } = require('../../utils/request');

Page({
  data: { id: null, device: null, telemetry: [], loading: true, error: '' },

  onLoad(options) {
    this.setData({ id: options.id });
    this.loadDetail();
  },

  async loadDetail() {
    this.setData({ loading: true, error: '' });
    try {
      const [device, page] = await Promise.all([
        request({ url: `/api/devices/${this.data.id}` }),
        request({ url: `/api/devices/${this.data.id}/telemetry?page=1&pageSize=5` })
      ]);
      this.setData({ device, telemetry: page.items });
    } catch (err) {
      this.setData({ error: err.message || '加载失败' });
    } finally {
      this.setData({ loading: false });
    }
  },

  onRefresh() {
    this.loadDetail();
  }
});
