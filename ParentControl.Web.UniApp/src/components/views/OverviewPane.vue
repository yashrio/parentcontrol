<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import QuickActions from '@/components/actions/QuickActions.vue'
import RemoteLaunch from '@/components/actions/RemoteLaunch.vue'
import ScreenViewer from '@/components/actions/ScreenViewer.vue'
import DeviceStats from '@/components/device/DeviceStats.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import NativeTag from '@/components/ui/NativeTag'
import PageHeader from '@/components/ui/PageHeader.vue'
import PanelCard from '@/components/ui/PanelCard.vue'
import { useScenarioManager } from '@/composables/useScenarioManager'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { mountMoment } from '@/utils/kitMotion'

// 概览页：一眼看到这台电脑的状态，最常用的远程操作都在这一页。
const emit = defineEmits<{
  (e: 'navigate', tab: 'scenarios' | 'settings'): void
}>()

const { selectedDevice } = useSelectedDevice()
const {
  scenarioTemplates,
  activeScenarioId,
  supportsScenarios,
  activateScenario,
} = useScenarioManager()

const switchingScenario = ref(false)

const device = selectedDevice
const statusText = computed(() => {
  if (!device.value) {
    return ''
  }
  if (device.value.isLocked) {
    return '已锁定'
  }
  return device.value.isOnline ? '在线' : '离线'
})

// 标题下的一句实话：今天用了多久、还剩多久
const fact = computed(() => {
  const current = device.value
  if (!current) {
    return ''
  }
  const unlimited = current.remainingSeconds >= 2147483647
  return unlimited
    ? `今天用了 ${Math.floor(current.usageSeconds / 60)} 分钟，没有限制时长。`
    : `今天用了 ${Math.floor(current.usageSeconds / 60)} 分钟，还剩 ${Math.floor(current.remainingSeconds / 60)} 分钟。`
})

// 定时关机的第一个时间（开了定时关机才有）
const shutdownText = computed(() => {
  const times = device.value?.scheduledShutdowns?.filter(item => item.isEnabled) ?? []
  return times.length ? `${times[0].time} 关机` : ''
})

const limitRows = computed(() => {
  const current = device.value
  if (!current) {
    return []
  }
  const on = (text: string) => ({ text, enabled: true })
  const off = () => ({ text: '未启用', enabled: false })
  return [
    {
      label: '每天可用',
      ...(current.enableDailyLimit ? on(`${current.maxDailyMinutes} 分钟`) : off()),
    },
    {
      label: '允许使用的时段',
      ...(current.enableTimeSlotLimit ? on(`${current.timeSlotsCount} 个`) : off()),
    },
    {
      label: '禁用的程序',
      ...(current.enableAppBlocking ? on(`${current.blockedAppsCount} 个`) : off()),
    },
    {
      label: '定时关机',
      ...(current.enableScheduledShutdown ? on(`${current.scheduledShutdownCount} 个时间`) : off()),
    },
    {
      label: '超时之后',
      ...on(current.actionOnTimeLimit === 1 ? '关闭电脑' : '锁定屏幕'),
    },
  ]
})

// 场景列表：第一行是不用场景时的默认规则，后面是各个场景
const scenarioRows = computed(() => {
  const rows = [{
    id: '',
    name: '默认规则',
    note: '按设置里的规则执行',
    state: activeScenarioId.value ? 'idle' : 'active',
  } as { id: string, name: string, note: string, state: 'active' | 'idle' | 'off' }]
  for (const scenario of scenarioTemplates.value ?? []) {
    // 说明：有描述用描述，没有就写每天几分钟；后面跟上它和别的场景不一样的地方
    const parts: string[] = []
    if (scenario.enableTimeSlotLimit) {
      parts.push(`${scenario.timeSlotsCount} 个时段`)
    }
    if (scenario.blockedAppsCount > 0) {
      parts.push(`禁用 ${scenario.blockedAppsCount} 个程序`)
    }
    if (scenario.actionOnTimeLimit === 1) {
      parts.push('超时后关机')
    }
    rows.push({
      id: scenario.id,
      name: scenario.name,
      note: [scenario.description || `每天 ${scenario.maxDailyMinutes} 分钟`, parts.join('，')].filter(Boolean).join('，'),
      state: activeScenarioId.value === scenario.id ? 'active' : (scenario.isEnabled ? 'idle' : 'off'),
    })
  }
  return rows
})

// 概览页最后的那句话：把这台电脑现在最要紧的一条规则用一句大白话说出来。
// 数字前后留了空格：这个动效是按空格把句子分成一段一段、依次点亮中文的句子没有空格，整句只会一次点亮。
const statement = computed(() => {
  const current = device.value
  if (!current) {
    return ''
  }
  const shutdown = current.scheduledShutdowns?.find(item => item.isEnabled)
  if (current.enableScheduledShutdown && shutdown) {
    return `到 ${shutdown.time} 必须关机：被应用拦下的关机，电脑端每 1 秒重试，直到关掉。`
  }
  if (current.enableDailyLimit) {
    const action = current.actionOnTimeLimit === 1 ? '关机' : '锁定屏幕'
    return `每天 ${current.maxDailyMinutes} 分钟，用完后${action}，到第二天 0 点重新开始计时。`
  }
  return '这台电脑现在没有任何限制：不限时长，也不定时关机。'
})

const statementRef = ref<any>(null)

onMounted(() => {
  // 发牌得到的动效（word-highlight）：滚动时这句话从一半的颜色逐段变成实色
  mountMoment(statementRef.value?.$el ?? statementRef.value)
})

// 切换场景会立即改变电脑上的限制，等电脑回应前不能重复点
async function switchScenario(scenarioId: string | null) {
  if (switchingScenario.value || scenarioId === activeScenarioId.value) {
    return
  }
  switchingScenario.value = true
  try {
    await activateScenario(scenarioId)
  }
  finally {
    switchingScenario.value = false
  }
}
</script>

<template>
  <view>
    <PageHeader eyebrow="概览" :title="device?.deviceId || ''" :description="fact">
      <template #facts>
        <view class="mt-3 flex flex-wrap items-center gap-2">
          <view class="pill">
            <view
              class="h-2 w-2 shrink-0 rounded-full"
              :class="device?.isLocked ? 'bg-amber-500' : (device?.isOnline ? `
                bg-emerald-500
              ` : `bg-gray-400`)"
            />
            {{ statusText }}
          </view>
          <view v-if="shutdownText" class="pill">
            <AppIcon name="power" />
            {{ shutdownText }}
          </view>
        </view>
      </template>
    </PageHeader>

    <view class="mt-7">
      <DeviceStats @navigate="emit('navigate', $event)" />
    </view>

    <!--
      电脑上分左右两栏（7 比 5，中间 24 像素），每栏里的面板保持自己的宽度；手机上排成一列：
      快速操作、现在的规则、场景、远程工具。
    -->
    <view
      class="
        mt-7 flex flex-col gap-4
        lg:grid lg:grid-cols-12 lg:gap-6
      "
    >
      <view
        class="
          flex flex-col gap-4
          lg:col-span-7
        "
      >
        <PanelCard title="快速操作" description="点一下就执行，马上生效">
          <QuickActions />
        </PanelCard>

        <PanelCard title="现在的规则" description="这台电脑现在按这些规则执行">
          <template #action>
            <AppButton @click="emit('navigate', 'settings')">
              修改设置
            </AppButton>
          </template>

          <view v-if="device?.activeScenarioId" class="app-note mb-4">
            <AppIcon name="info" />
            现在用的是场景，每天可用多长时间、哪些时段能用以场景为准；下面是设置里的默认规则。
          </view>

          <NativeTag tag="ul" class="rows">
            <NativeTag
              v-for="row in limitRows" :key="row.label" tag="li" class="
                last:border-b-0
              "
            >
              <text class="rows__name">{{ row.label }}</text>
              <text class="rows__value" :class="row.enabled ? '' : 'muted'">{{ row.text }}</text>
            </NativeTag>
          </NativeTag>
        </PanelCard>
      </view>

      <view
        class="
          flex flex-col gap-4
          lg:col-span-5
        "
      >
        <PanelCard title="场景" description="一整套规则，点一下就切换">
          <template #action>
            <AppButton @click="emit('navigate', 'scenarios')">
              管理场景
            </AppButton>
          </template>

          <view v-if="!supportsScenarios" class="t-body muted">
            电脑端版本过低，不支持场景。
          </view>
          <NativeTag v-else tag="ul" class="rows">
            <NativeTag
              v-for="row in scenarioRows" :key="row.id" tag="li" class="
                last:border-b-0
              "
            >
              <text class="rows__name">{{ row.name }}</text>
              <view class="rows__value">
                <view v-if="row.state === 'active'" class="pill">
                  <view class="h-2 w-2 shrink-0 rounded-full bg-ink" />
                  使用中
                </view>
                <AppButton
                  v-else-if="row.state === 'idle'"
                  small
                  :disabled="switchingScenario"
                  @click="switchScenario(row.id === '' ? null : row.id)"
                >
                  启用
                </AppButton>
                <text v-else class="muted">已停用</text>
              </view>
              <NativeTag tag="p" class="muted">
                {{ row.note }}
              </NativeTag>
            </NativeTag>
          </NativeTag>
        </PanelCard>

        <PanelCard title="远程工具" body-class="p-0">
          <view
            class="
              border-b border-line px-4 py-4
              lg:px-5
            "
          >
            <RemoteLaunch />
          </view>
          <view
            class="
              px-4 py-4
              lg:px-5
            "
          >
            <ScreenViewer />
          </view>
        </PanelCard>
      </view>
    </view>

    <!-- 最后一句：这台电脑现在最要紧的一条规则 -->
    <NativeTag ref="statementRef" tag="section" class="console-statement" data-moment="word-highlight" aria-label="现在最要紧的一条规则">
      <NativeTag tag="p" class="mo-wh__text">
        {{ statement }}
      </NativeTag>
    </NativeTag>
  </view>
</template>
