const { request } = require('../../utils/request');

function levelText(level) {
    return ['提示', '预警', '严重'][level] || '未知';
}

function statusText(status) {
    return ['待处理', '已确认', '已解决'][status] || '未知';
}

Page({
    data: { alarms: [], loading: true, error: '' },

    onShow() {
        this.loadAlarms();
    },

    async loadAlarms() {
        this.setData({ loading: true, error: '' });
        try {
            const page = await request({ url: '/api/alarms?page=1&pageSize=20' });
            this.setData({
                alarms: page.items.map(a => ({
                    ...a,
                    levelText: levelText(a.level),
                    statusText: statusText(a.status)
                }))
            });
        } catch (err) {
            this.setData({ error: err.message || '加载失败' });
        } finally {
            this.setData({ loading: false });
        }
    },

    async onAck(e) {
        const id = e.currentTarget.dataset.id;
        await request({ url: `/api/alarms/${id}/ack`, method: 'POST' });
        this.loadAlarms();
    },

    async onResolve(e) {
        const id = e.currentTarget.dataset.id;
        await request({ url: `/api/alarms/${id}/resolve`, method: 'POST' });
        this.loadAlarms();
    }
});
