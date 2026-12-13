import { ref } from 'vue'
import { apiFetch } from '@/services/api'
import { useAppStore } from '@/stores/app'

// 设备状态刷新服务
export function useDeviceStatusRefresh() {
  const appStore = useAppStore()
  const refreshInterval = ref<number | null>(null)

  // 刷新所有在线设备
  const refreshAllDevices = async () => {
    try {
      // 未登录或登录失效时 apiFetch 返回 null，此时登录状态已由它切回未登录
      const response = await apiFetch('/api/devices/online-details')

      if (!response) {
        return []
      }

      if (!response.ok) {
        console.error('Failed to fetch online devices:', response.status)
        return []
      }

      const devices = await response.json()
      console.log('Online devices:', devices)

      // 获取当前设备ID，过滤掉自己
      const myDeviceId = uni.getStorageSync('deviceId')
      console.log('My deviceId:', myDeviceId)

      // 过滤掉自己的设备
      const filteredDevices = (devices as any[]).filter(d => d.deviceId !== myDeviceId)
      console.log('Filtered devices (excluding self):', filteredDevices)

      // 更新store中的设备列表
      appStore.updateOnlineDevices(filteredDevices)

      // 如果有选中的设备，同步其配置到配置表单
      if (appStore.selectedDeviceId) {
        const selectedDevice = filteredDevices.find(d => d.deviceId === appStore.selectedDeviceId)
        if (selectedDevice) {
          console.log('Refreshing config for selected device:', selectedDevice.deviceId)
          appStore.setSelectedDevice(selectedDevice.deviceId)
        }
      }

      // 如果没有选中的设备，自动选择第一个
      if (filteredDevices.length > 0 && !appStore.selectedDeviceId) {
        console.log('Auto-selecting first device:', filteredDevices[0].deviceId)
        appStore.setSelectedDevice(filteredDevices[0].deviceId)
      }

      // 存储到本地存储
      uni.setStorageSync('onlineDevices', filteredDevices)

      return filteredDevices
    }
    catch (error) {
      console.error('Error refreshing all devices:', error)
      return []
    }
  }

  // 刷新指定设备状态
  const refreshDeviceStatus = async (deviceId: string) => {
    if (!deviceId || deviceId === '') {
      // 空deviceId表示刷新所有设备
      await refreshAllDevices()
    }
    else {
      await refreshAllDevices()
    }
  }

  // 开始自动刷新
  const startAutoRefresh = (deviceId: string = '', intervalSeconds: number = 5) => {
    // 停止旧的刷新
    stopAutoRefresh()

    // 立即刷新一次
    refreshDeviceStatus(deviceId)

    // 开始定期刷新
    refreshInterval.value = window.setInterval(() => {
      refreshDeviceStatus(deviceId)
    }, intervalSeconds * 1000) as unknown as number

    console.log(`Started auto-refresh every ${intervalSeconds} seconds`)
  }

  // 停止自动刷新
  const stopAutoRefresh = () => {
    if (refreshInterval.value !== null) {
      clearInterval(refreshInterval.value)
      refreshInterval.value = null
      console.log('Stopped auto-refresh')
    }
  }

  // 清理
  const cleanup = () => {
    stopAutoRefresh()
  }

  return {
    refreshDeviceStatus,
    refreshAllDevices,
    startAutoRefresh,
    stopAutoRefresh,
    cleanup,
  }
}
