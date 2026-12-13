import type { PropType } from 'vue'
import { defineComponent, h } from 'vue'

// 浏览器原生的输入框。uni-app 的 <input> 不支持日期、时间这类类型，所以这里直接创建原生元素。
// 只在电脑端使用（鼠标操作浏览器自带的日期、时间控件最顺手）；手机端用 uni-app 的选择器。
// 样式见 App.vue 里的 .native-input。
export default defineComponent({
  name: 'NativeInput',
  props: {
    type: { type: String as PropType<'date' | 'time' | 'text'>, default: 'text' },
    value: { type: String, default: '' },
    min: { type: String, default: undefined },
    max: { type: String, default: undefined },
    disabled: { type: Boolean, default: false },
  },
  emits: {
    input: (_value: string) => true,
  },
  setup(props, { emit }) {
    return () => h('input', {
      class: 'native-input',
      type: props.type,
      value: props.value,
      min: props.min,
      max: props.max,
      disabled: props.disabled,
      onInput: (event: Event) => {
        emit('input', (event.target as HTMLInputElement).value)
      },
    })
  },
})
