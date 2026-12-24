const BASE_URL = 'http://47.108.192.43:5045';

function request({ url, method = 'GET', data }) {
    return new Promise((resolve, reject) => {
        const token = wx.getStorageSync('token');
        wx.request({
            url: BASE_URL + url,
            method,
            data,
            header: {
                'Content-Type': 'application/json',
                ...(token ? { Authorization: 'Bearer ' + token } : {})
            },
            success(res) {
                if (res.statusCode === 401) {
                    if (url !== '/api/auth/login') {
                        wx.removeStorageSync('token');
                        wx.reLaunch({ url: '/pages/login/login' });
                    }
                    reject(new Error('用户名或密码错误'));
                    return;
                }
                if (res.statusCode >= 200 && res.statusCode < 300) {
                    resolve(res.data);
                } else {
                    reject(new Error((res.data && res.data.message) || `请求失败: ${res.statusCode}`));
                }
            },
            fail(err) {
                reject(new Error(err.errMsg || '网络错误'));
            }
        });
    });
}

module.exports = { request, BASE_URL };
