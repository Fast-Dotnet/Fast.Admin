// Copyright © 2018-Present 小方
// SPDX-License-Identifier: Apache-2.0
// 
// 本文件依据 Apache License 2.0 授权，完整条款见仓库根目录 LICENSE。
// 本软件按“原样”提供，相关免责声明及责任限制以许可证及适用法律为准。
// 版权来源、合法使用与二次开发责任说明见仓库根目录 README.md。

using Fast.Center.Domain;
using Fast.CenterLog.Domain;
using Fast.Core;
using Fast.NET.Core;
using Fast.Shared;
using Fast.SqlSugar;
using SqlSugar;

namespace Fast.Scheduler.LocalJob;

/// <summary>
/// 禁用连续30天未在所属租户登录且无有效业务请求的普通职员本地作业
/// </summary>
public class DisableInactiveTenantUserLocalJob : ISchedulerJob
{
    /// <inheritdoc />
    public SchedulerLocalJobInfo GetLocalJob()
    {
        return new SchedulerLocalJobInfo
        {
            JobName = "禁用长期未登录职员本地作业",
            JobGroup = SchedulerJobGroupEnum.System,
            BeginTime = new DateTime(1970, 01, 01),
            EndTime = null,
            TriggerType = TriggerTypeEnum.Cron,
            Cron = "0 5 0 * * ?",
            Week = null,
            DailyStartTime = null,
            DailyEndTime = null,
            IntervalSecond = null,
            RunTimes = null,
            WarnTime = null,
            RetryTimes = null,
            RetryMillisecond = null,
            MailMessage = MailMessageEnum.Error,
            Description = "每天00:05检查最近30天无成功登录且无有效业务请求的普通职员，仅禁用当前租户登录身份，不撤销会话。"
        };
    }

    /// <inheritdoc />
    public async Task<string> Execute(IServiceProvider serviceProvider, ISqlSugarClient db, SchedulerJobLocalLogInfo logInfo)
    {
        // 进入方法的一瞬间记录时间
        DateTime dateTime = DateTime.Now;
        DateTime cutoff = dateTime.Date.AddDays(-30);
        DateTime firstMonth = new(cutoff.Year, cutoff.Month, 1);
        DateTime firstWeek = cutoff.AddDays(-(((int)cutoff.DayOfWeek + 6) % 7));

        // 系统级作业只管理正常营业租户的普通职员，不处理平台账号和管理员身份。
        List<long> tenantIds = await db.Queryable<TenantModel>()
            .Where(t => t.Status == CommonStatusEnum.Enable && t.TenantType == TenantTypeEnum.Common)
            .Select(t => t.TenantId)
            .ToListAsync();
        if (tenantIds.Count == 0)
        {
            return "没有需要检查的普通租户。";
        }

        var employeeList = await db.Queryable<TenantUserModel>()
            .ClearFilter<IBaseTEntity>()
            .Where(t => tenantIds.Contains(t.TenantId) && t.Status == CommonStatusEnum.Enable)
            .Where(t => t.UserType == UserTypeEnum.None)
            .Where(t => t.CreatedTime != null && t.CreatedTime < cutoff)
            .Select(t => new {t.TenantId, t.EmployeeId})
            .ToListAsync();
        if (employeeList.Count == 0)
        {
            return "没有达到30天检查条件的职员。";
        }

        // 解析服务
        ISqlSugarEntityService _sqlSugarEntityService = serviceProvider.GetService<ISqlSugarEntityService>();
        // 获取 CenterLog 库的连接字符串配置
        ConnectionSettingsOptions connectionSetting =
            await _sqlSugarEntityService.GetConnectionSetting(CommonConst.Default.TenantId, CommonConst.Default.TenantNo,
                DatabaseTypeEnum.CenterLog);
        ConnectionConfig connectionConfig = SqlSugarContext.GetConnectionConfig(connectionSetting);

        using var logDb = new SqlSugarClient(connectionConfig);
        // 加载Aop
        SugarEntityFilter.LoadSugarAop(FastContext.HostEnvironment.IsDevelopment(), logDb);

        var recentLogins = new HashSet<(long TenantId, long EmployeeId)>();
        var recentRequests = new HashSet<(long TenantId, long EmployeeId)>();

        // 仅查询最近30天访问日志的月分表。
        var visitLogTableInfos = logDb.SplitHelper<VisitLogModel>()
            .GetTables()
            .Where(t => t.Date >= firstMonth && t.Date <= dateTime)
            .ToList();
        // 仅查询最近30天请求日志的周分表。
        var requestLogTableInfos = logDb.SplitHelper<RequestLogModel>()
            .GetTables()
            .Where(t => t.Date >= firstWeek && t.Date <= dateTime)
            .ToList();

        if (visitLogTableInfos.Count == 0 && requestLogTableInfos.Count == 0)
        {
            throw new InvalidOperationException("未找到有效的访问日志和请求日志分表，已中止职员禁用检查。");
        }

        foreach (SplitTableInfo tableInfo in visitLogTableInfos)
        {
            var rows = await logDb.Queryable<VisitLogModel>()
                .AS(tableInfo.TableName)
                .ClearFilter<IBaseTEntity>()
                .Where(wh => wh.VisitType == VisitTypeEnum.Login && wh.CreatedTime >= cutoff && wh.CreatedTime <= dateTime)
                .Where(wh => wh.CreatedUserId != null)
                .Select(t => new {t.TenantId, t.CreatedUserId})
                .Distinct()
                .ToListAsync();

            foreach (var row in rows)
            {
                if (row.CreatedUserId is { } employeeId)
                {
                    recentLogins.Add((row.TenantId, employeeId));
                }
            }
        }

        // 仅统计本次检查范围内的职员，全部登录过时无需查询请求日志。
        int loginCount = employeeList.Count(t => recentLogins.Contains((t.TenantId, t.EmployeeId)));
        if (loginCount == employeeList.Count)
        {
            return $"符合检查条件：{employeeList.Count}人；最近30天均有登录记录。";
        }

        // 只统计业务访问，鉴权、通知和回调等后台请求不计入活跃。
        List<HttpRequestActionEnum> businessActions =
        [
            HttpRequestActionEnum.Paged, HttpRequestActionEnum.Query, HttpRequestActionEnum.Add, HttpRequestActionEnum.Edit,
            HttpRequestActionEnum.Delete, HttpRequestActionEnum.Submit, HttpRequestActionEnum.Upload,
            HttpRequestActionEnum.Download,
            HttpRequestActionEnum.Import, HttpRequestActionEnum.Export
        ];

        foreach (SplitTableInfo tableInfo in requestLogTableInfos)
        {
            var rows = await logDb.Queryable<RequestLogModel>()
                .AS(tableInfo.TableName)
                .ClearFilter<IBaseTEntity>()
                .Where(wh => wh.IsSuccess && wh.CreatedTime >= cutoff && wh.CreatedTime <= dateTime)
                .Where(wh => wh.TenantId != null)
                .Where(wh => wh.CreatedUserId != null)
                .Where(wh => businessActions.Contains(wh.OperationAction))
                .Select(t => new {t.TenantId, t.CreatedUserId})
                .Distinct()
                .ToListAsync();

            foreach (var row in rows)
            {
                if (row.TenantId is { } tenantId && row.CreatedUserId is { } employeeId)
                {
                    recentRequests.Add((tenantId, employeeId));
                }
            }
        }

        // 同一职员可能在多个周分表中有业务请求，按租户和职员统计一次。
        var disabledEmployeeList = new List<(long TenantId, long EmployeeId)>();
        int requestCount = 0;
        foreach (var employee in employeeList)
        {
            if (recentLogins.Contains((employee.TenantId, employee.EmployeeId)))
            {
                continue;
            }

            if (recentRequests.Contains((employee.TenantId, employee.EmployeeId)))
            {
                requestCount++;
                continue;
            }

            disabledEmployeeList.Add((employee.TenantId, employee.EmployeeId));
        }

        int disabledCount = 0;

        // 仅修改当前租户仍符合条件的普通职员，按租户分批更新，不撤销会话。
        foreach (IGrouping<long, (long TenantId, long EmployeeId)> group in disabledEmployeeList.GroupBy(gb => gb.TenantId))
        {
            long tenantId = group.Key;
            foreach (long[] batch in group.Select(sl => sl.EmployeeId).Chunk(200))
            {
                disabledCount += await db.Updateable<TenantUserModel>()
                    .SetColumns(t => new TenantUserModel {Status = CommonStatusEnum.Disable, RowVersion = t.RowVersion + 1})
                    .Where(t => t.TenantId == tenantId && batch.Contains(t.EmployeeId))
                    .Where(t => t.Status == CommonStatusEnum.Enable && t.UserType == UserTypeEnum.None)
                    .Where(t => t.CreatedTime != null && t.CreatedTime < cutoff)
                    .ExecuteCommandAsync();
            }
        }

        return $"符合检查条件：{employeeList.Count}人；最近30天有登录：{loginCount}人；无登录但有业务请求：{requestCount}人；禁用：{disabledCount}人。";
    }
}
