<script lang="ts" setup>
import { AlertType, useAlertStore } from '../alert/alertStore'
import { usePageStore } from '../page/pageStore'
import { ImageFormat } from './imageFormatEnum'

const pageStore = usePageStore()
const alertStore = useAlertStore()
const { t } = useI18n()

interface Props {
    show: boolean
}
const props = defineProps<Props>()
enum ImageUploadMode {
    Wikimedia,
    Custom,
    Ai
}
const selectedImageUploadMode = ref<ImageUploadMode>(ImageUploadMode.Wikimedia)

const emit = defineEmits(['close'])
const imageLoaded = ref(false)

const primaryLabel = ref(t('image.upload.buttons.loadPreview'))
watch(imageLoaded, (val) => {
    if (selectedImageUploadMode.value === ImageUploadMode.Ai) {
        return
    }
    if (val) {
        primaryLabel.value = t('image.upload.buttons.useImage')
    } else {
        primaryLabel.value = t('image.upload.buttons.loadPreview')
    }
})

interface StylePreset {
    key: string
    emoji: string
    prompt: string
}

const stylePresets: StylePreset[] = [
    { key: 'plush', emoji: '🧸', prompt: 'A soft, plush toy interpretation of the concept, everything made of fabric, felt, and stuffing, stitched seams visible, rounded shapes, cozy and friendly, objects slightly imperfect and handmade, soft interactions, warm emotional tone' },
    { key: 'plastic', emoji: '🧼', prompt: 'A shiny plastic world, smooth surfaces, reflective materials, vibrant colors, toy-like objects, injection-molded look, clean edges, playful but artificial, slightly exaggerated proportions' },
    { key: 'metal', emoji: '⚙️', prompt: 'A heavy industrial environment, all elements made of steel, iron, and mechanical parts, visible joints, gears, pistons, high weight and tension, functional and engineered feeling' },
    { key: 'cardboard', emoji: '📦', prompt: 'A handcrafted world made from cardboard and paper, visible folds, cut edges, glue seams, layered structures, slightly rough textures, DIY aesthetic' },
    { key: 'collage', emoji: '🧩', prompt: 'A mixed-material composition combining wood, metal, plastic, paper, and fabric, each element clearly distinct, collage-like assembly, contrasting textures, layered meaning' },
    { key: 'fairytale', emoji: '🏰', prompt: 'A magical storybook interpretation, symbolic environments, slightly exaggerated proportions, whimsical elements, narrative feeling, objects behaving in metaphorical ways' },
    { key: 'glass', emoji: '🧊', prompt: 'A transparent world made of glass and crystal, refractions, reflections, light passing through elements, fragile but precise, clean geometry' },
    { key: 'nature', emoji: '🌿', prompt: 'A fully organic environment, elements made of plants, roots, water, stone, and growth patterns, natural processes representing the concept' },
    { key: 'modular', emoji: '🧱', prompt: 'A modular construction world made of interlocking blocks, clear structure, repeatable units, visible assembly logic, playful but systematic' },
    { key: 'neural', emoji: '🧠', prompt: 'A network-like environment inspired by neural structures, connections, signals flowing, organic-digital hybrid, emphasis on relationships and interactions' },
    { key: 'energy', emoji: '🔥', prompt: 'A minimal but intense representation using only energy, light, vectors, motion, and fields, no human objects, pure abstraction of forces and interaction' },
    { key: 'retro', emoji: '🕹️', prompt: 'A pixel-art inspired environment, grid-based structure, simplified forms, symbolic representation, nostalgic but functional, No Text!' },
]

const selectedStyle = ref<StylePreset>(stylePresets[0])
const isGenerating = ref(false)

const wikimediaUrl = ref('')
const allowedExtensions = ['jpeg', 'jpg', 'png', 'svg', 'gif']
const showWikimediaError = ref(false)

interface WikimediaPreviewResult {
    imageFound: boolean
    imageThumbUrl: string
}
const wikiMediaPreviewUrl = ref('')
const { $logger } = useNuxtApp()

async function loadWikimediaImage() {
    const data = {
        url: wikimediaUrl.value
    }
    const result = await $api<WikimediaPreviewResult>('/apiVue/ImageUploadModal/GetWikimediaPreview', {
        mode: 'cors',
        credentials: 'include',
        method: 'POST',
        body: data,
        onResponseError(context) {
            $logger.error(`fetch Error: ${context.response?.statusText}`, [{ response: context.response, host: context.request }])

        }
    })
    if (result.imageFound) {
        wikiMediaPreviewUrl.value = result.imageThumbUrl
    } else {
        wikiMediaPreviewUrl.value = ''
    }
}
watch(wikimediaUrl, (url) => {
    if (allowedExtensions.some(end => url.endsWith(end))) {
        showWikimediaError.value = false
        loadWikimediaImage()
    } else {
        showWikimediaError.value = true
    }
})

watch(wikiMediaPreviewUrl, (url) => {
    if (selectedImageUploadMode.value === ImageUploadMode.Wikimedia && url?.length > 0)
        imageLoaded.value = true
    else if (selectedImageUploadMode.value === ImageUploadMode.Wikimedia && (url == null || url?.length <= 0))
        imageLoaded.value = false
})

const imgFile = ref<File>()
const customImgUrl = ref('')
const showTypeError = ref(false)
const imageTypes = ['image/jpeg', 'image/jpg', 'image/png', 'image/svg', 'image/gif']

function handleImageChange(e: any) {
    const files = e.target.files || e.dataTransfer.files

    if (files.length > 0 && imageTypes.some(end => files[0].type === end)) {
        showTypeError.value = false
        createImage(files[0])
    }
    else showTypeError.value = true
}
const onDragOver = ref(false)

const handlePaste = (e: ClipboardEvent) => {
    if (!props.show) {
        return
    }

    const items = e.clipboardData?.items
    if (!items) {
        return
    }

    for (const item of items) {
        if (imageTypes.includes(item.type)) {
            const file = item.getAsFile()
            if (file) {
                selectedImageUploadMode.value = ImageUploadMode.Custom
                showTypeError.value = false
                createImage(file)
                e.preventDefault()
                return
            }
        }
    }
}

watch(() => props.show, (visible) => {
    if (visible) {
        document.addEventListener('paste', handlePaste)
    } else {
        document.removeEventListener('paste', handlePaste)
    }
})

onUnmounted(() => {
    document.removeEventListener('paste', handlePaste)
})

function createImage(file: File) {
    imgFile.value = file
    const previewImgUrl = URL.createObjectURL(file)
    customImgUrl.value = previewImgUrl
}

watch(customImgUrl, (url) => {
    if (selectedImageUploadMode.value === ImageUploadMode.Custom && url?.length > 0)
        imageLoaded.value = true
    else if (selectedImageUploadMode.value === ImageUploadMode.Custom && (url == null || url?.length <= 0))
        imageLoaded.value = false
})

watch(selectedImageUploadMode, (mode) => {
    if (mode === ImageUploadMode.Ai) {
        imageLoaded.value = false
        return
    }
    if ((selectedImageUploadMode.value === ImageUploadMode.Wikimedia && wikiMediaPreviewUrl.value.length > 0) || (selectedImageUploadMode.value === ImageUploadMode.Custom && customImgUrl.value.length > 0)) {
        imageLoaded.value = true
    } else {
        imageLoaded.value = false
    }
})

const licenseConfirmed = ref(false)

interface AiGenerateResponse {
    success: boolean
    errorMessage: string | null
}

const generateAiImage = async () => {
    isGenerating.value = true
    try {
        const result = await $api<AiGenerateResponse>('/apiVue/AiImageGeneration/Generate', {
            method: 'POST',
            mode: 'cors',
            credentials: 'include',
            body: {
                pageId: pageStore.id,
                stylePreset: selectedStyle.value.prompt
            },
            onResponseError(context) {
                $logger.error(`fetch Error: ${context.response?.statusText}`, [{ response: context.response, host: context.request }])
            }
        })

        if (result.success) {
            emit('close')
            alertStore.openAlert(AlertType.Success, { text: t('image.upload.ai.success') })
            pageStore.refreshPageImage()
            resetModal()
        } else {
            alertStore.openAlert(AlertType.Error, { text: result.errorMessage ?? t('image.upload.ai.error') })
        }
    } catch {
        alertStore.openAlert(AlertType.Error, { text: t('image.upload.ai.error') })
    } finally {
        isGenerating.value = false
    }
}

const handlePrimaryAction = () => {
    if (selectedImageUploadMode.value === ImageUploadMode.Ai) {
        generateAiImage()
    } else {
        upload()
    }
}

async function upload() {
    let url
    let data
    if (selectedImageUploadMode.value === ImageUploadMode.Wikimedia) {
        url = '/apiVue/ImageUploadModal/SaveWikimediaImage'
        data = {
            pageId: pageStore.id,
            url: wikimediaUrl.value
        }
    } else {
        url = '/apiVue/ImageUploadModal/SaveCustomImage'

        data = new FormData()
        if (imgFile.value == null)
            return

        data.append('file', imgFile.value)
        data.append('pageId', pageStore.id.toString())
        data.append('licenseOwner', 'Eigenes Werk / freie Lizenz')
    }
    const result = await $api<boolean>(url, {
        body: data,
        method: 'POST',
        mode: 'cors',
        credentials: 'include',
        onResponseError(context) {
            $logger.error(`fetch Error: ${context.response?.statusText}`, [{ response: context.response, host: context.request }])

        }
    })

    if (result) {
        emit('close')
        alertStore.openAlert(AlertType.Success, { text: t('success.page.saveImage') })
        pageStore.refreshPageImage()
        resetModal()
    } else {
        alertStore.openAlert(AlertType.Error, { text: t('error.page.saveImageError ') })
    }
}

const disablePrimaryButton = computed(() => {
    if (selectedImageUploadMode.value === ImageUploadMode.Ai) {
        return isGenerating.value
    }
    if (selectedImageUploadMode.value === ImageUploadMode.Wikimedia && imageLoaded.value) {
        return false
    } else if (selectedImageUploadMode.value === ImageUploadMode.Custom && imageLoaded.value && licenseConfirmed.value) {
        return false
    } else {
        return true
    }
})

const currentPrimaryLabel = computed(() => {
    if (selectedImageUploadMode.value === ImageUploadMode.Ai) {
        return isGenerating.value ? t('image.upload.ai.generating') : t('image.upload.ai.generate')
    }
    return primaryLabel.value
})

function resetModal() {
    selectedImageUploadMode.value = ImageUploadMode.Wikimedia
    imageLoaded.value = false
    wikimediaUrl.value = ''
    showWikimediaError.value = false
    wikiMediaPreviewUrl.value = ''
    imgFile.value = undefined
    customImgUrl.value = ''
    showTypeError.value = false
    licenseConfirmed.value = false
    selectedStyle.value = stylePresets[0]
    isGenerating.value = false
}
</script>

<template>
    <Modal :show="props.show" :show-cancel-btn="true" @close="emit('close')" @primary-btn="handlePrimaryAction"
        :primary-btn-label="currentPrimaryLabel" :disabled="disablePrimaryButton" container-class="image-upload-modal">
        <template v-slot:header>
            {{ t('image.upload.header') }}
        </template>
        <template v-slot:body>
            <div v-if="selectedImageUploadMode !== ImageUploadMode.Ai" class="upload-notice">
                <font-awesome-icon :icon="['fas', 'circle-info']" class="upload-notice-icon" />
                {{ t('image.upload.warnings.attention') }}
            </div>

            <div class="mode-tabs">
                <button class="mode-tab" :class="{ active: selectedImageUploadMode === ImageUploadMode.Wikimedia }"
                    @click="selectedImageUploadMode = ImageUploadMode.Wikimedia">
                    <font-awesome-icon icon="fa-solid fa-globe" class="mode-tab-icon" />
                    {{ t('image.upload.options.wikimedia') }}
                </button>
                <button class="mode-tab" :class="{ active: selectedImageUploadMode === ImageUploadMode.Custom }"
                    @click="selectedImageUploadMode = ImageUploadMode.Custom">
                    <font-awesome-icon icon="fa-solid fa-upload" class="mode-tab-icon" />
                    {{ t('image.upload.options.custom') }}
                </button>
                <button class="mode-tab" :class="{ active: selectedImageUploadMode === ImageUploadMode.Ai }"
                    @click="selectedImageUploadMode = ImageUploadMode.Ai">
                    <font-awesome-icon icon="fa-solid fa-wand-magic-sparkles" class="mode-tab-icon" />
                    {{ t('image.upload.options.ai') }}
                </button>
            </div>

            <Transition name="fade">
                <div v-if="selectedImageUploadMode === ImageUploadMode.Wikimedia" class="content">
                    <p class="wikimedia-hint">
                        {{ t('image.upload.wikimedia.info') }}
                        <font-awesome-icon :icon="['fas', 'circle-info']" v-tooltip="t('image.upload.wikimedia.tip')"
                            class="wikimedia-tip-icon" />
                    </p>

                    <div class="form-group">
                        <label class="input-label">{{ t('image.upload.wikimedia.urlLabel') }}</label>
                        <input class="form-control wikimedia-url-input" v-model="wikimediaUrl"
                            placeholder="https://commons.wikimedia.org/wiki/File:..." />
                    </div>
                    <div v-if="showWikimediaError" class="alert alert-warning">
                        {{ t('image.upload.warnings.allowedFormats', { formats: allowedExtensions.join(', ') }) }}
                    </div>

                    <div v-if="imageLoaded" class="image-preview-container">
                        <b>{{ t('image.upload.preview') }}</b>
                        <Image :src="wikiMediaPreviewUrl" :format="ImageFormat.Page" class="image-preview"
                            :square="true" />
                    </div>
                </div>
                <div v-else-if="selectedImageUploadMode === ImageUploadMode.Custom"
                    class="imageupload-dropzone-container">
                    <div class="imageupload-dropzone" @drop.prevent="handleImageChange"
                        :class="{ 'active': onDragOver }" @dragover.prevent="onDragOver = true"
                        @dragleave.prevent="onDragOver = false">
                        <input type="file" class="imageupload-dropzone-input" :accept="imageTypes.join(', ')"
                            name="file" id="imageUpload" v-on:change="handleImageChange" />
                        <font-awesome-icon icon="fa-solid fa-cloud-arrow-up" class="dropzone-icon" />
                        <div class="dropzone-text">
                            {{ t('image.upload.dropzone.dragHere') }}
                        </div>
                        <div class="dropzone-actions">
                            <label for="imageUpload" class="btn memo-button btn-primary dropzone-btn">
                                {{ t('image.upload.buttons.chooseFile') }}
                            </label>
                            <div class="paste-hint">
                                {{ t('image.upload.dropzone.pasteHint') }}
                            </div>
                        </div>
                    </div>
                    <div v-if="showTypeError" class="alert alert-warning">
                        {{ t('image.upload.warnings.allowedFormats', { formats: allowedExtensions.join(', ') }) }}
                    </div>
                    <div v-if="imageLoaded" class="image-preview-container">
                        <b>{{ t('image.upload.preview') }}</b>
                        <Image :src="customImgUrl" :format="ImageFormat.Page" class="image-preview" :square="true" />
                    </div>
                    <div v-if="imageLoaded" class="license-container">
                        <label class="license-checkbox-label" @click.prevent="licenseConfirmed = !licenseConfirmed">
                            <input type="checkbox" v-model="licenseConfirmed" class="license-checkbox" />
                            {{ t('image.upload.license.confirmation') }}
                        </label>
                    </div>
                </div>
                <div v-else-if="selectedImageUploadMode === ImageUploadMode.Ai" class="ai-content">
                    <p class="ai-info">
                        <font-awesome-icon :icon="['fas', 'wand-magic-sparkles']" class="ai-info-icon" />
                        {{ t('image.upload.ai.info') }}
                    </p>

                    <div class="style-label">{{ t('image.upload.ai.styleLabel') }}</div>
                    <div class="style-grid">
                        <button v-for="style in stylePresets" :key="style.key" class="style-card"
                            :class="{ selected: selectedStyle.key === style.key }" @click="selectedStyle = style"
                            :disabled="isGenerating">
                            <span class="style-emoji">{{ style.emoji }}</span>
                            <span class="style-name">{{ t(`image.upload.ai.styles.${style.key}`) }}</span>
                        </button>
                    </div>

                    <div v-if="isGenerating" class="generating-indicator">
                        <font-awesome-icon icon="fa-solid fa-spinner" spin class="generating-spinner" />
                        {{ t('image.upload.ai.generating') }}
                    </div>
                </div>
            </Transition>
        </template>
    </Modal>
</template>

<style lang="less" scoped>
@import (reference) '~~/assets/includes/imports.less';

.upload-notice {
    display: flex;
    align-items: flex-start;
    gap: 8px;
    font-size: 13px;
    line-height: 1.5;
    color: @memo-grey-dark;
    background: @memo-grey-lightest;
    border-radius: 6px;
    padding: 10px 14px;
    margin-bottom: 20px;

    .upload-notice-icon {
        color: @memo-blue-link;
        margin-top: 3px;
        flex-shrink: 0;
    }
}

.mode-tabs {
    display: flex;
    gap: 0;
    border-bottom: 2px solid @memo-grey-light;
    margin-bottom: 20px;

    .mode-tab {
        flex: 1;
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 8px;
        padding: 10px 16px;
        border: none;
        background: none;
        color: @memo-grey-dark;
        font-size: 14px;
        font-weight: 500;
        cursor: pointer;
        position: relative;
        transition: color 0.2s;

        &::after {
            content: '';
            position: absolute;
            bottom: -2px;
            left: 0;
            right: 0;
            height: 2px;
            background: transparent;
            transition: background 0.2s;
        }

        &:hover {
            color: @memo-blue-link;
        }

        &.active {
            color: @memo-blue-link;

            &::after {
                background: @memo-blue-link;
            }
        }

        .mode-tab-icon {
            font-size: 15px;
        }
    }
}

.content {
    .wikimedia-hint {
        font-size: 14px;
        line-height: 1.6;
        color: @memo-grey-darker;
        margin-bottom: 16px;

        .wikimedia-tip-icon {
            color: @memo-blue-link;
            cursor: pointer;
            margin-left: 4px;
        }
    }

    .input-label {
        display: block;
        font-size: 13px;
        font-weight: 500;
        color: @memo-grey-darker;
        margin-bottom: 6px;
    }

    .wikimedia-url-input {
        border-radius: 6px;
        border: 1px solid @memo-grey-light;
        padding: 10px 14px;
        font-size: 14px;
        transition: border-color 0.2s;

        &:focus {
            border-color: @memo-blue-link;
            outline: none;
            box-shadow: 0 0 0 3px @memo-blue-light-transparent;
        }
    }
}

.imageupload-dropzone-container {
    .imageupload-dropzone {
        width: 100%;
        min-height: 180px;
        border: 2px dashed @memo-grey-light;
        border-radius: 12px;
        background: @memo-grey-lightest;
        display: flex;
        justify-content: center;
        align-items: center;
        flex-direction: column;
        text-align: center;
        padding: 28px 20px;
        gap: 8px;
        transition: border-color 0.2s, background 0.2s;
        cursor: default;

        &:hover {
            border-color: @memo-blue-link;
        }

        &.active {
            border-color: @memo-blue-link;
            background: @memo-blue-light-transparent;
        }

        .imageupload-dropzone-input {
            display: none;
        }

        .dropzone-icon {
            font-size: 36px;
            color: @memo-blue-link;
            opacity: 0.7;
        }

        .dropzone-text {
            font-size: 15px;
            color: @memo-grey-darker;
        }

        .dropzone-actions {
            display: flex;
            flex-direction: column;
            align-items: center;
            gap: 6px;
            margin-top: 4px;

            .dropzone-btn {
                font-size: 13px;
                padding: 6px 20px;
                border-radius: 6px;
                cursor: pointer;
                margin: 0;
            }
        }

        .paste-hint {
            font-size: 12px;
            color: @memo-grey;
        }
    }
}

.image-preview-container,
.license-container {
    padding-top: 20px;
    width: 100%;
}

.image-preview-container {
    .image-preview {
        display: flex;
        justify-content: center;
        align-items: center;
    }
}

.license-checkbox-label {
    display: flex;
    align-items: flex-start;
    gap: 8px;
    cursor: pointer;
    font-size: 14px;
    line-height: 1.4;
    color: @memo-grey-dark;

    .license-checkbox {
        margin-top: 3px;
        flex-shrink: 0;
    }
}

.ai-content {
    .ai-info {
        font-size: 14px;
        line-height: 1.6;
        color: @memo-grey-darker;
        margin-bottom: 16px;

        .ai-info-icon {
            color: @memo-blue-link;
            margin-right: 6px;
        }
    }

    .style-label {
        font-size: 13px;
        font-weight: 500;
        color: @memo-grey-darker;
        margin-bottom: 10px;
    }

    .style-grid {
        display: grid;
        grid-template-columns: repeat(3, 1fr);
        gap: 8px;

        .style-card {
            display: flex;
            flex-direction: column;
            align-items: center;
            gap: 4px;
            padding: 12px 8px;
            border: 2px solid @memo-grey-light;
            border-radius: 8px;
            background: white;
            cursor: pointer;
            transition: border-color 0.2s, background 0.2s;

            &:hover {
                border-color: @memo-blue-link;
                background: @memo-grey-lightest;
            }

            &.selected {
                border-color: @memo-blue-link;
                background: @memo-blue-light-transparent;
            }

            &:disabled {
                opacity: 0.5;
                cursor: not-allowed;
            }

            .style-emoji {
                font-size: 24px;
                line-height: 1;
            }

            .style-name {
                font-size: 11px;
                text-align: center;
                color: @memo-grey-darker;
                line-height: 1.3;
            }
        }
    }

    .generating-indicator {
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 10px;
        margin-top: 20px;
        padding: 16px;
        background: @memo-grey-lightest;
        border-radius: 8px;
        font-size: 14px;
        color: @memo-grey-darker;

        .generating-spinner {
            color: @memo-blue-link;
            font-size: 18px;
        }
    }
}
</style>