import type { ScenarioTemplate, ScenarioTemplateInfo } from '@/types'
import { computed, ref } from 'vue'
import { useAppStore } from '@/stores/app'
import { webSocketService } from '@/services/websocket'
import { MessageType, RemoteActionType } from '@/types'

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

  // 激活场景
  const activateScenario = async (scenarioId: string | null) => {
    if (!appStore.selectedDeviceId) {
      uni.showToast({ title: '请先选择设备', icon: 'none' })
      return false
    }

    isLoading.value = true
    try {
      const success = webSocketService.sendCommand(
        appStore.selectedDeviceId,
        RemoteActionType.UpdateConfig,
        {
          type: 'activateScenario',
          scenarioId,
        },
      )

      if (success) {
        uni.showToast({
          title: scenarioId ? '场景已激活' : '已切换默认配置',
          icon: 'success',
        })
        // 刷新设备状态
        setTimeout(() => {
          refreshDeviceStatus()
        }, 500)
        return true
      }
      else {
        uni.showToast({ title: '激活失败', icon: 'none' })
        return false
      }
    }
    catch (error) {
      console.error('Failed to activate scenario:', error)
      uni.showToast({ title: '激活失败', icon: 'none' })
      return false
    }
    finally {
      isLoading.value = false
    }
  }

  // 关闭场景（切换到默认配置）
  const closeScenario = async () => {
    return activateScenario(null)
  }

  // 添加场景
  const addScenario = async (scenario: Partial<ScenarioTemplate>) => {
    if (!appStore.selectedDeviceId) {
      uni.showToast({ title: '请先选择设备', icon: 'none' })
      return false
    }

    isLoading.value = true
    try {
      const newScenario: ScenarioTemplate = {
        id: '', // 由客户端生成
        name: scenario.name || '新场景',
        description: scenario.description || '',
        isEnabled: true,
        maxDailyMinutes: scenario.maxDailyMinutes || 120,
        enableDailyLimit: scenario.enableDailyLimit ?? true,
        enableTimeSlotLimit: scenario.enableTimeSlotLimit ?? false,
        allowedTimeSlots: scenario.allowedTimeSlots || [],
        actionOnTimeLimit: scenario.actionOnTimeLimit || RemoteActionType.LockScreen,
        timeLimitWarningSeconds: scenario.timeLimitWarningSeconds || 300,
        timeLimitActionDelaySeconds: scenario.timeLimitActionDelaySeconds || 60,
        blockedApps: scenario.blockedApps || [],
      }

      const success = webSocketService.sendCommand(
        appStore.selectedDeviceId,
        RemoteActionType.UpdateConfig,
        {
          type: 'addScenario',
          scenario: newScenario,
        },
      )

      if (success) {
        uni.showToast({ title: '场景已添加', icon: 'success' })
        setTimeout(() => refreshDeviceStatus(), 500)
        return true
      }
      else {
        uni.showToast({ title: '添加失败', icon: 'none' })
        return false
      }
    }
    catch (error) {
      console.error('Failed to add scenario:', error)
      uni.showToast({ title: '添加失败', icon: 'none' })
      return false
    }
    finally {
      isLoading.value = false
    }
  }

  // 更新场景
  const updateScenario = async (scenario: ScenarioTemplate) => {
    if (!appStore.selectedDeviceId) {
      uni.showToast({ title: '请先选择设备', icon: 'none' })
      return false
    }

    isLoading.value = true
    try {
      const success = webSocketService.sendCommand(
        appStore.selectedDeviceId,
        RemoteActionType.UpdateConfig,
        {
          type: 'updateScenario',
          scenario,
        },
      )

      if (success) {
        uni.showToast({ title: '场景已更新', icon: 'success' })
        setTimeout(() => refreshDeviceStatus(), 500)
        return true
      }
      else {
        uni.showToast({ title: '更新失败', icon: 'none' })
        return false
      }
    }
    catch (error) {
      console.error('Failed to update scenario:', error)
      uni.showToast({ title: '更新失败', icon: 'none' })
      return false
    }
    finally {
      isLoading.value = false
    }
  }

  // 删除场景
  const deleteScenario = async (scenarioId: string) => {
    if (!appStore.selectedDeviceId) {
      uni.showToast({ title: '请先选择设备', icon: 'none' })
      return false
    }

    isLoading.value = true
    try {
      const success = webSocketService.sendCommand(
        appStore.selectedDeviceId,
        RemoteActionType.UpdateConfig,
        {
          type: 'deleteScenario',
          scenarioId,
        },
      )

      if (success) {
        uni.showToast({ title: '场景已删除', icon: 'success' })
        setTimeout(() => refreshDeviceStatus(), 500)
        return true
      }
      else {
        uni.showToast({ title: '删除失败', icon: 'none' })
        return false
      }
    }
    catch (error) {
      console.error('Failed to delete scenario:', error)
      uni.showToast({ title: '删除失败', icon: 'none' })
      return false
    }
    finally {
      isLoading.value = false
    }
  }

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
    isLoading,
    activateScenario,
    closeScenario,
    addScenario,
    updateScenario,
    deleteScenario,
    refreshDeviceStatus,
  }
}
