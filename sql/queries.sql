use devicevision;

-- 查每台设备最新一条遥测
WITH ranked AS (
    SELECT t.DeviceId, t.Value, t.CollectedAtUtc,
    ROW_NUMBER() OVER (
        PARTITION BY DeviceId 
        ORDER BY CollectedAtUtc DESC, Id DESC
        ) AS rn
    FROM telemetry t

)

SELECT d.Code, r.Value, r.CollectedAtUtc
FROM ranked r
JOIN devices d ON d.Id = r.DeviceId
WHERE r.rn = 1
ORDER BY d.Code;

-- 统计每台设备各状态的告警数量

SELECT
    d.Code,
    SUM(CASE WHEN a.Status = 'OPEN' THEN 1 ELSE 0 END) AS OpenCount,
    SUM(CASE WHEN a.Status = 'ACK' THEN 1 ELSE 0 END) AS AckCount,
    SUM(CASE WHEN a.Status = 'RESOLVED' THEN 1 ELSE 0 END) AS ResolvedCount
FROM devices d
LEFT JOIN alarms a ON a.DeviceId = d.Id
GROUP BY d.Id, d.Code
ORDER BY d.Code;

-- 统计每台设备各状态的告警数量

SELECT
    DATE(CollectedAtUtc) AS Day,
    AVG(Value)           AS AvgValue
FROM telemetry
WHERE DeviceId = 1 
    AND CollectedAtUtc >= '2026-12-01 00:00:00' 
    AND CollectedAtUtc < '2026-12-23 00:00:00'
GROUP BY DATE(CollectedAtUtc)
