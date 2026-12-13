<script setup lang="ts">
// 居中的对话框：标题、内容、底部按钮。电脑和手机上都是这个样子，只是宽度不同。
// 底部是工具包的一对按钮：取消是文字链，确定是实心的主按钮。
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import { ref } from 'vue'
import { useResponsive } from '@/composables/useResponsive'
import AppButton from './AppButton.vue'
import AppIcon from './AppIcon.vue'
import NativeTag from './NativeTag'

const props = withDefaults(defineProps<{
  title?: string
  description?: string
  // 为空时不显示确认按钮
  confirmText?: string
  cancelText?: string
  showCancel?: boolean
  // 确认按钮等待电脑回应期间不能重复点，也不能关掉对话框
  busy?: boolean
  contentClass?: string
}>(), {
  title: '',
  description: '',
  confirmText: '确定',
  cancelText: '取消',
  showCancel: true,
  busy: false,
  contentClass: '',
})

const emit = defineEmits<{
  (e: 'confirm'): void
  (e: 'close'): void
}>()

const { isDesktop } = useResponsive()
const popupRef = ref<InstanceType<typeof UniPopup>>()

function open() {
  popupRef.value?.open()
}

function close() {
  popupRef.value?.close()
}

// 电脑上点空白处关闭对话框是常见习惯；手机上保留内容，避免误触丢掉刚填的东西
function onMaskClick() {
  if (isDesktop.value && !props.busy) {
    emit('close')
  }
}

defineExpose({ open, close })
</script>

<template>
  <UniPopup
    ref="popupRef"
    type="center"
    :is-mask-click="false"
    mask-background-color="rgba(13, 42, 28, 0.5)"
    @mask-click="onMaskClick"
  >
    <view class="app-dialog">
      <view class="app-dialog__head">
        <view class="min-w-0">
          <NativeTag v-if="title" tag="h2" class="t-card app-dialog__title">
            {{ title }}
          </NativeTag>
          <view v-if="description" class="t-small muted mt-0.5">
            {{ description }}
          </view>
        </view>
        <NativeTag tag="button" type="button" class="icon-btn -mr-2 -mt-1" aria-label="关闭" @click="emit('close')">
          <AppIcon name="x" :size="20" />
        </NativeTag>
      </view>

      <view class="app-dialog__body" :class="contentClass">
        <slot />
      </view>

      <view v-if="showCancel || confirmText" class="app-dialog__foot">
        <AppButton v-if="showCancel" @click="emit('close')">
          {{ cancelText }}
        </AppButton>
        <AppButton v-if="confirmText" kind="primary" :disabled="busy" @click="emit('confirm')">
          {{ busy ? '处理中…' : confirmText }}
        </AppButton>
      </view>
    </view>
  </UniPopup>
</template>
