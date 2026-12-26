// Copyright © 2018-Present 小方
// SPDX-License-Identifier: Apache-2.0
// 
// 本文件依据 Apache License 2.0 授权，完整条款见仓库根目录 LICENSE。
// 本软件按“原样”提供，相关免责声明及责任限制以许可证及适用法律为准。
// 版权来源、合法使用与二次开发责任说明见仓库根目录 README.md。

namespace Fast.Center.Domain;

/// <summary>
/// 租户配置选项枚举
/// </summary>
[Flags]
[FastEnum("租户配置选项枚举")]
public enum TenantOptionsEnum : long
{
    /// <summary>
    /// 无
    /// </summary>
    [Description("无")]
    None = 0,

    /// <summary>
    /// 单点登录
    /// </summary>
    /// <remarks>同一应用、租户、用户及设备类型仅保留最后一次登录，不同设备类型可同时在线</remarks>
    [Description("单点登录")]
    SingleLogin = 1L << 0,

    /// <summary>
    /// 登录后身份验证
    /// </summary>
    [Description("登录后身份验证")]
    LoginIdentityVerificationOpen = 1L << 1
}
