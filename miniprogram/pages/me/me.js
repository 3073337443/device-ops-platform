const { BASE_URL } = require('../../utils/request');

const ROLE_TEXT = { Admin: '管理员', Operator: '操作员', Viewer: '访客' };

Page({
  data: { user: null, initial: '', roleText: '', apiBase: '' },

  onShow() {
    if (!wx.getStorageSync('token')) {
      wx.reLaunch({ url: '/pages/login/login' });
      return;
    }
    const user = wx.getStorageSync('user') || {};
    this.setData({
      user,
      initial: (user.displayName || user.username || '?').slice(0, 1),
      roleText: ROLE_TEXT[user.role] || user.role || '',
      apiBase: BASE_URL.replace(/^https?:\/\//, '')
    });
  },

  onLogout() {
    wx.showModal({
      title: '退出登录',
      content: '确定退出当前账号？',
      success: (res) => {
        if (!res.confirm) return;
        wx.removeStorageSync('token');
        wx.removeStorageSync('user');
        wx.reLaunch({ url: '/pages/login/login' });
      }
    });
  }
});
