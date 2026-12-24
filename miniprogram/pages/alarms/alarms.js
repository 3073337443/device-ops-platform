const { request } = require('../../utils/request');

// 定稿「口袋监控台」告警页：待处理 / 已确认 / 已解决 三个分段，卡片就地确认 / 解决。
const TABS = [
  { key: 'open', label: '待处理', status: 0 },
  { key: 'ack', label: '已确认', status: 1 },
  { key: 'resolved', label: '已解决', status: 2 },
];
const LEVELS = {
  0: { key: 'info', text: '提示', color: '#8FA0B5' },
  1: { key: 'warn', text: '预警', color: '#F59E0B' },
  2: { key: 'alarm', text: '严重', color: '#EF4444' },
};
const EMPTY = {
  open: { title: '当班待处理告警已清空', desc: '没有推送，回来时下拉刷新；新告警会回到「待处理」。' },
  ack: { title: '这一栏还没有记录', desc: '确认过的告警会出现在这里，解决后归档到「已解决」。' },
  resolved: { title: '这一栏还没有记录', desc: '解决过的告警会归档在这里。' },
};
const STRIP = {
  ok: '已连接 · 5s 采样 · Good',
  loading: '连接中 · 正在读取…',
  error: '已断开 · 点此重试',
};
const PAGE_SIZE = 20;
// 演示场景（换电柜）的读数名；以后设备有多指标时换成指标名，或直接用后端 message
const METRIC = '柜内温度';

function pad2(n) {
  return n < 10 ? '0' + n : '' + n;
}

// 后端 DateTime 是不带时区后缀的 UTC（如 2026-12-24T08:50:27.435），按 UTC 解析后转本地显示
function parseUtc(value) {
  if (!value) return null;
  const s = String(value);
  const d = /(?:Z|[+-]\d{2}:?\d{2})$/.test(s) ? new Date(s) : new Date(s + 'Z');
  return isNaN(d.getTime()) ? null : d;
}

function timeOf(value) {
  const d = parseUtc(value);
  if (!d) return '--:--:--';
  return pad2(d.getHours()) + ':' + pad2(d.getMinutes()) + ':' + pad2(d.getSeconds());
}

function clockNow() {
  const d = new Date();
  return pad2(d.getHours()) + ':' + pad2(d.getMinutes()) + ':' + pad2(d.getSeconds());
}

function lastedText(createdAtUtc) {
  const d = parseUtc(createdAtUtc);
  if (!d) return '刚刚触发';
  const mins = Math.max(0, Math.floor((Date.now() - d.getTime()) / 60000));
  if (mins < 1) return '刚刚触发';
  if (mins < 60) return '已持续 ' + mins + ' 分钟';
  const h = Math.floor(mins / 60);
  const m = mins % 60;
  return m ? '已持续 ' + h + ' 小时 ' + m + ' 分' : '已持续 ' + h + ' 小时';
}

// 标题用「读数 + 超过哪道阈值」的中文结构句；拿不到阈值时退回后端 message
function headlineOf(a) {
  const lv = LEVELS[a.level] || LEVELS[0];
  const unit = a.unit ? ' ' + a.unit : '';
  const thr = a.level === 2 ? a.criticalThreshold : (a.level === 1 ? a.warningThreshold : null);
  if (a.triggerValue !== null && a.triggerValue !== undefined && thr !== null && thr !== undefined) {
    return METRIC + ' ' + a.triggerValue + unit + '，超过' + lv.text + '阈值 ' + thr + unit;
  }
  return a.message || (lv.text + '告警');
}

function itemOf(a) {
  const lv = LEVELS[a.level] || LEVELS[0];
  const status = typeof a.status === 'number' ? a.status : 0;
  let footText = '';
  let footMono = false;
  if (status === 0) {
    footText = lastedText(a.createdAtUtc);
    footMono = true;
  } else if (status === 1) {
    const by = a.acknowledgedByName;
    footText = by
      ? timeOf(a.acknowledgedAtUtc) + ' ' + by + '确认'
      : timeOf(a.acknowledgedAtUtc) + ' 已确认';
  } else {
    footText = timeOf(a.resolvedAtUtc) + ' 已解决';
  }
  return {
    id: a.id,
    deviceId: a.deviceId,
    status: status,
    levelKey: lv.key,
    levelText: lv.text,
    levelColor: lv.color,
    timeText: timeOf(a.createdAtUtc),
    title: headlineOf(a),
    deviceLine: (a.deviceName || '未知设备') + ' · ' + (a.deviceCode || '--'),
    footText: footText,
    footMono: footMono,
  };
}

function tabsWithCounts(counts) {
  return TABS.map(function (t, i) {
    return { key: t.key, label: t.label, count: counts ? counts[i] : 0 };
  });
}

Page({
  data: {
    tab: 'open',
    tabs: tabsWithCounts([0, 0, 0]),
    alarms: [],
    loading: true,
    loadingMore: false,
    hasMore: false,
    error: '',
    stripMode: 'loading',
    stripText: STRIP.loading,
    nowText: '--:--:--',
    emptyTitle: EMPTY.open.title,
    emptyDesc: EMPTY.open.desc,
  },

  onLoad() {
    this._seq = 0;
    this._page = 1;
    this._loaded = false;
    this._busy = false;
  },

  onShow() {
    // 第一次进来显示加载态；从别的页面回来时静默刷新，不闪一下
    this.refresh({ showLoading: !this._loaded });
  },

  onPullDownRefresh() {
    this.refresh({ showLoading: false }).then(function () {
      wx.stopPullDownRefresh();
    });
  },

  onReachBottom() {
    this.loadMore();
  },

  onTapTab(e) {
    const key = e.currentTarget.dataset.key;
    if (key === this.data.tab) return;
    const copy = EMPTY[key] || EMPTY.open;
    this._page = 1;
    this.setData({
      tab: key,
      alarms: [],
      hasMore: false,
      loadingMore: false,
      error: '',
      emptyTitle: copy.title,
      emptyDesc: copy.desc,
    });
    this.refresh({ showLoading: true });
  },

  onReload() {
    this.refresh({ showLoading: true });
  },

  onStripTap() {
    if (this.data.stripMode === 'error') this.refresh({ showLoading: true });
  },

  statusOf(tabKey) {
    const t = TABS.find(function (x) { return x.key === tabKey; });
    return t ? t.status : 0;
  },

  async refresh(opts) {
    const showLoading = !opts || opts.showLoading !== false;
    const seq = ++this._seq;
    const status = this.statusOf(this.data.tab);
    if (showLoading) {
      this.setData({ loading: true, error: '', stripMode: 'loading', stripText: STRIP.loading });
    }
    try {
      const results = await Promise.all([
        request({ url: '/api/alarms?status=' + status + '&page=1&pageSize=' + PAGE_SIZE }),
        ...TABS.map(function (t) {
          return request({ url: '/api/alarms?status=' + t.status + '&page=1&pageSize=1' });
        }),
      ]);
      if (seq !== this._seq) return;
      const list = results[0];
      const counts = results.slice(1).map(function (p) { return p.total || 0; });
      const total = list.total || 0;
      const alarms = (list.items || []).map(itemOf);
      this._page = 1;
      this._loaded = true;
      this.setData({
        alarms: alarms,
        tabs: tabsWithCounts(counts),
        hasMore: alarms.length < total,
        loading: false,
        loadingMore: false,
        error: '',
        stripMode: 'ok',
        stripText: STRIP.ok,
        nowText: clockNow(),
      });
    } catch (err) {
      if (seq !== this._seq) return;
      this.setData({
        loading: false,
        loadingMore: false,
        alarms: [],
        hasMore: false,
        error: (err && err.message) || '网络错误',
        stripMode: 'error',
        stripText: STRIP.error,
        nowText: clockNow(),
      });
    }
  },

  async loadMore() {
    if (this.data.loading || this.data.loadingMore || !this.data.hasMore) return;
    const seq = this._seq;
    const status = this.statusOf(this.data.tab);
    const page = this._page + 1;
    this.setData({ loadingMore: true });
    try {
      const res = await request({ url: '/api/alarms?status=' + status + '&page=' + page + '&pageSize=' + PAGE_SIZE });
      if (seq !== this._seq) return;
      const items = (res.items || []).map(itemOf);
      const merged = this.data.alarms.concat(items);
      this._page = page;
      this.setData({
        alarms: merged,
        hasMore: merged.length < (res.total || 0),
        loadingMore: false,
      });
    } catch (err) {
      if (seq === this._seq) this.setData({ loadingMore: false });
    }
  },

  onOpenDevice(e) {
    const id = e.currentTarget.dataset.id;
    if (!id) return;
    wx.navigateTo({ url: '/pages/device-detail/device-detail?id=' + id });
  },

  onAck(e) {
    this.act(e.currentTarget.dataset.id, 'ack', '已确认');
  },

  onResolve(e) {
    this.act(e.currentTarget.dataset.id, 'resolve', '已解决');
  },

  async act(id, action, okText) {
    if (this._busy) return;
    this._busy = true;
    try {
      await request({ url: '/api/alarms/' + id + '/' + action, method: 'POST' });
      wx.showToast({ title: okText, icon: 'success', duration: 1200 });
      await this.refresh({ showLoading: false });
    } catch (err) {
      wx.showToast({ title: (err && err.message) || '操作失败', icon: 'none' });
    } finally {
      this._busy = false;
    }
  },
});
