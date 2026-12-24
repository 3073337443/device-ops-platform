const { request } = require('../../utils/request');

Page({
  data: { username: 'admin', password: '', loading: false, error: '' },

  onUsernameInput(e) {
    this.setData({ username: e.detail.value });
  },

  onPasswordInput(e) {
    this.setData({ password: e.detail.value });
  },

  async onLogin() {
    if (!this.data.username || !this.data.password) {
      this.setData({ error: '请输入用户名和密码' });
      return;
    }

    this.setData({ loading: true, error: '' });
    try {
      const data = await request({
        url: '/api/auth/login',
        method: 'POST',
        data: {
          username: this.data.username,
          password: this.data.password
        }
      });
      wx.setStorageSync('token', data.token);
      wx.setStorageSync('user', {
        username: data.username,
        displayName: data.displayName,
        role: data.role
      });
      wx.reLaunch({ url: '/pages/dashboard/dashboard' });
    } catch (err) {
      this.setData({ error: err.message || '登录失败' });
    } finally {
      this.setData({ loading: false });
    }
  }
});
