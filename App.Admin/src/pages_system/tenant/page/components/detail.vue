<template>
	<FaPopup ref="faPopupRef" title="租户详情" height="70%" position="bottom" closable>
		<view class="page-detail__popup">
			<FaField label="租户名称" :value="formData.tenantName" selectable />
			<FaField label="租户编号" :value="formData.tenantNo" copyable />
			<FaField label="租户编码" :value="formData.tenantCode" copyable />
			<FaField label="租户简称" :value="formData.shortName" selectable />
			<FaField label="租户英文名称" :value="formData.spellName" selectable />
			<FaField label="版本" center>
				<FaTag name="EditionEnum" :value="formData.edition" />
			</FaField>
			<FaField label="租户类型" center>
				<FaTag name="TenantTypeEnum" :value="formData.tenantType" />
			</FaField>
			<FaField label="机器人名称" :value="formData.robotName" selectable />
			<FaField label="状态" center>
				<FaTag name="CommonStatusEnum" :value="formData.status" />
			</FaField>
			<FaField label="Logo">
				<FaImage :src="formData.logoUrl" width="150rpx" height="150rpx" />
			</FaField>

			<wd-divider content-position="left">管理员信息</wd-divider>
			<FaField label="管理员名称" :value="formData.adminName" selectable />
			<FaField label="管理员手机" :value="formData.adminMobile" copyable />
			<FaField label="管理员邮箱" :value="formData.adminEmail" copyable />
			<FaField label="管理员电话" :value="formData.adminPhone" copyable />

			<wd-divider content-position="left">阿里云</wd-divider>
			<FaField label="签名名称" :value="formData.aliyunSignName" selectable />

			<wd-divider content-position="left">配置选项</wd-divider>
			<FaCheckboxGroup :name="false" :model-value="formData.tenantOptions" type="square" disabled>
				<wd-checkbox :name="TenantOptionsEnum.SingleLogin">单点登录</wd-checkbox>
				<wd-checkbox :name="TenantOptionsEnum.LoginIdentityVerificationOpen">登录后身份验证</wd-checkbox>
			</FaCheckboxGroup>

			<wd-divider content-position="left">其他信息</wd-divider>
			<FaField label="创建人" :value="formData.createdUserName" selectable />
			<FaField label="创建时间" :value="formData.createdTime" selectable />
			<FaField label="更新人" :value="formData.updatedUserName" selectable />
			<FaField label="更新时间" :value="formData.updatedTime" selectable />
		</view>
	</FaPopup>
</template>

<script setup lang="ts">
import { ref, shallowRef } from "vue";
import { throttle } from "@fast-china/utils";
import { TenantOptionsEnum } from "@/api/enums/TenantOptionsEnum";
import { tenantApi } from "@/api/services/Center/tenant";
import type { QueryTenantDetailOutput } from "@/api/services/Center/tenant/models/QueryTenantDetailOutput";
import type { FaPopupInstance } from "@/components";

defineOptions({
	name: "SystemTenantDetail",
});

const faPopupRef = ref<FaPopupInstance>();

const formData = shallowRef<QueryTenantDetailOutput>({});

const detail = throttle(
	async (tenantId: string) =>
		await faPopupRef.value.open(async () => {
			formData.value = await tenantApi.queryTenantDetail(tenantId);
		})
);

defineExpose({
	detail,
});
</script>
