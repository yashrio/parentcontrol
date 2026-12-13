import type { ScenarioTemplate } from '@/types'
import { computed, ref } from 'vue'
import { useAppStore } from '@/stores/app'
import { webSocketService } from '@/services/websocket'
import { MessageType, RemoteActionType } from '@/types'
import { deviceSupportsScenarios } from '@/utils/deviceCapabilities'
import { clampNumber, normalizeProcessName, SETTINGS_LIMITS } from '@/utils/settingsLimits'

function normalizeScenarioPayload(scenario: Partial<ScenarioTemplate>, keepId: boolean): ScenarioTemplate {
  return {
    id: keepId ? (scenario.id || '') : '',
    name: scenario.name?.trim() || '新场景',
    description: scenario.description || '',
    isEnabled: scenario.isEnabled ?? true,
    maxDailyMinutes: clampNumber(
      scenario.maxDailyMinutes,
      SETTINGS_LIMITS.maxDailyMinutes.min,
      SETTINGS_LIMITS.maxDailyMinutes.max,
      SETTINGS_LIMITS.maxDailyMinutes.default,
    ),
    enableDailyLimit: scenario.enableDailyLimit ?? true,
    enableTimeSlotLimit: scenario.enableTimeSlotLimit ?? false,
    allowedTimeSlots: scenario.allowedTimeSlots || [],
    actionOnTimeLimit: scenario.actionOnTimeLimit === RemoteActionType.Shutdown
      ? RemoteActionType.Shutdown
      : RemoteActionType.LockScreen,
    timeLimitWarningSeconds: clampNumber(
      scenario.timeLimitWarningSeconds,
      SETTINGS_LIMITS.timeLimitWarningSeconds.min,
      SETTINGS_LIMITS.timeLimitWarningSeconds.max,
      SETTINGS_LIMITS.timeLimitWarningSeconds.default,
    ),
    timeLimitActionDelaySeconds: clampNumber(
      scenario.timeLimitActionDelaySeconds,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
    ),
    blockedApps: (scenario.blockedApps || []).map((app) => {
      const processName = normalizeProcessName(app.processName)
      return {
        name: app.name?.trim() || processName,
        processName,
        executablePath: app.executablePath?.trim() || undefined,
        isEnabled: app.isEnabled ?? true,
        enableBlockTimeSlots: app.enableBlockTimeSlots ?? false,
        blockTimeSlots: app.blockTimeSlots || [],
        blockCount: app.blockCount ?? 0,
      }
    }),
  }
}

// 场景管理
export function useScenarioManager() {
  const appStore = useAppStore()

  // 当前选中设备的场景列表
  const scenarioTemplates = computed(() => {
    return appStore.deviceStatus?.scenarioTemplates || []
  })

  // 当前激活的场景ID
  const activeScenarioId = computed(() => {
    return appStore.deviceStatus?.activeScenarioId || null
  })

  // 当前激活的场景
  const activeScenario = computed(() => {
    return scenarioTemplates.value.find(s => s.id === activeScenarioId.value) || null
  })

  // 是否正在加载
  const isLoading = ref(false)

  // 旧版电脑端不支持场景指令，对它发这类指令会重置电脑上的设置
  const supportsScenarios = computed(() => deviceSupportsScenarios(appStore.deviceStatus))

  // 发送场景指令，等电脑回传结果后再提示，避免“已激活”和通用结果提示重复出现
  const sendScenarioCommand = async (
    data: Record<string, any>,
    successTitle: string,
  ): Promise<boolean> => {
    if (!appStore.selectedDeviceId) {
      uni.showToast({ title: '请先选择设备', icon: 'none' })
      return false
    }

    if (!deviceSupportsScenarios(appStore.deviceStatus)) {
      uni.showToast({
        title: '电脑端版本过低，不支持场景功能',
        icon: 'none',
        duration: 3000,
      })
      return false
    }

    isLoading.value = true
    try {
      const result = await webSocketService.sendCommandWithResult(
        appStore.selectedDeviceId,
        RemoteActionType.UpdateConfig,
        data,
      )

      if (result.message) {
        uni.showToast({
          title: result.success ? successTitle : result.message,
          icon: result.success ? 'success' : 'none',
        })
      }

      if (result.success) {
        // 刷新设备状态
        setTimeout(() => {
          refreshDeviceStatus()
        }, 500)
        return true
      }
      return false
    }
    catch (error) {
      console.error('Failed to send scenario command:', error)
      uni.showToast({ title: '操作失败', icon: 'none' })
      return false
    }
    finally {
      isLoading.value = false
    }
  }

  // 激活场景
  const activateScenario = (scenarioId: string | null) =>
    sendScenarioCommand(
      { type: 'activateScenario', scenarioId },
      scenarioId ? '场景已激活' : '已切换默认配置',
    )

  // 关闭场景（切换到默认配置）
  const closeScenario = async () => {
    return activateScenario(null)
  }

  // 添加场景
  const addScenario = (scenario: Partial<ScenarioTemplate>) =>
    sendScenarioCommand(
      { type: 'addScenario', scenario: normalizeScenarioPayload(scenario, false) },
      '场景已添加',
    )

  // 更新场景
  const updateScenario = (scenario: ScenarioTemplate) =>
    sendScenarioCommand(
      { type: 'updateScenario', scenario: normalizeScenarioPayload(scenario, true) },
      '场景已更新',
    )

  // 删除场景
  const deleteScenario = (scenarioId: string) =>
    sendScenarioCommand({ type: 'deleteScenario', scenarioId }, '场景已删除')

  // 刷新设备状态
  const refreshDeviceStatus = async () => {
    if (!appStore.selectedDeviceId)
      return

    try {
      await webSocketService.send({
        type: MessageType.Heartbeat,
        deviceId: appStore.selectedDeviceId,
      })
    }
    catch (error) {
      console.error('Failed to refresh status:', error)
    }
  }

  // 场景选项（用于选择器）
  const scenarioOptions = computed(() => {
    const options = [
      { label: '默认配置', value: '' },
    ]
    scenarioTemplates.value.forEach((scenario) => {
      options.push({
        label: `${scenario.name}${scenario.isEnabled ? '' : ' (已禁用)'}`,
        value: scenario.id,
      })
    })
    return options
  })

  return {
    scenarioTemplates,
    activeScenarioId,
    activeScenario,
    scenarioOptions,
    supportsScenarios,
    isLoading,
    activateScenario,
    closeScenario,
    addScenario,
    updateScenario,
    deleteScenario,
    refreshDeviceStatus,
  }
}
