const { request } = require('../../utils/request');

Page({
  data: { devices: [], loading: true, error: '' },

  onShow() {
    this.loadDevices();
  },

  async loadDevices() {
    this.setData({ loading: true, error: '' });
    try {
      const devices = await request({ url: '/api/devices' });
      this.setData({ devices });
    } catch (err) {
      this.setData({ error: err.message || '加载失败' });
    } finally {
      this.setData({ loading: false });
    }
  },

  onTapDevice(e) {
    const id = e.currentTarget.dataset.id;
    wx.navigateTo({ url: `/pages/device-detail/device-detail?id=${id}` });
  },

  onLogout() {
    wx.removeStorageSync('token');
    wx.removeStorageSync('user');
    wx.reLaunch({ url: '/pages/login/login' });
  },

  onOpenAlarms() {
    wx.navigateTo({ url: '/pages/alarms/alarms' });
  }

});
