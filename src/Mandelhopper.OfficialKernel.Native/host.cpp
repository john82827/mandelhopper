// SPDX-License-Identifier: GPL-3.0-or-later
// Official Mandelbulber 2.34 OpenCL host preparation, compiled from the pinned upstream
// sources (static Qt). It reproduces what cRenderJob + cOpenClEngineRenderFractal do before
// the first kernel launch and hands the results to managed code: program source, build
// options, constant buffer, dynamic data, texture data and Perlin seeds. No OpenCL calls
// happen here. Plan: docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md (phase 1).
// Scene overrides (camera, size, ...) are applied by the caller to the .fract text before
// mh_ok_create, because the upstream settings decoder resets all parameters on every decode.
#include <cstring>
#include <cstdlib>
#include <cmath>
#include <mutex>
#include <new>
#include <memory>
#include <string>
#include <QByteArray>
#include <QMap>
#include <QString>
#include <QStringList>

#include "calculate_distance.hpp"
#include <chrono>
#include <cmath>
#include "camera_target.hpp"
#include "common_math.h"
#include "dof.hpp"
#include "error_message.hpp"
#include "render_worker.hpp"
#include "fractal.h"
#include "fractal_container.hpp"
#include "files.h"
#include "fractparams.hpp"
#include "initparameters.hpp"
#include "material.h"
#include "nine_fractals.hpp"
#include "opencl_dynamic_data.hpp"
#include "opencl_textures_data.h"
#include "parameters.hpp"
#include "perlin_noise_octaves.h"
#include "render_data.hpp"
#include "settings.hpp"
#include "system_data.hpp"
#include "system_directories.hpp"
#include <QCryptographicHash>
#include <QDir>
#include <QLocale>
#include "texture.hpp"
#include "write_log.hpp"
#include "formula/definition/all_fractal_list.hpp"
#include "opencl/fractal_cl.h"
#include "opencl/fractparams_cl.hpp"
#include "opencl/input_data_structures.h"
#include "opencl/mesh_export_data_cl.h"
// Monte Carlo / tile processing of RenderMulti: nested types come from the upstream class.
#include <QApplication>
#include "cimage.hpp"
#include "denoiser.h"
#include "global_data.hpp"
#include "opencl_engine_render_fractal.h"
#include "opencl_scheduler.h"
#include "opencl_worker_output_queue.h"
#include "rectangle.hpp"
#include "rendered_tile_data.hpp"

namespace
{
std::string lastError;
}

// Replacement for the Qt signal used by the extracted methods.
template <class... T>
static void mh_show_error(const QString &text, T &&...)
{
	lastError = text.toStdString();
}

class MhOfficialHost
{
public:
	enum enumClRenderEngineMode
	{
		clRenderEngineTypeNone = 0,
		clRenderEngineTypeFast = 1,
		clRenderEngineTypeLimited = 2,
		clRenderEngineTypeFull = 3
	};

	// cOpenClEngine::AddInclude (opencl_engine.cpp), verbatim
	static void AddInclude(QByteArray &program, const QString &filePath)
	{
		program.append(QString("\n#include \"" + filePath + "\"\n").toUtf8());
	}
	static QString toCamelCase(const QString &s);
	void CreateListOfHeaderFiles(QStringList &clHeaderFiles);
	void CreateListOfIncludes(const QStringList &clHeaderFiles, const QString &openclPathSlash,
		std::shared_ptr<const cParameterContainer> params, const QString &openclEnginePath,
		QByteArray &programEngine);
	void LoadSourceWithMainEngine(const QString &openclEnginePath, QByteArray &programEngine);
	void SetParametersForDistanceEstimationMethod(cNineFractals *fractals, sParamRender *paramRender);
	void CreateListOfUsedFormulas(
		cNineFractals *fractals, std::shared_ptr<const cFractalContainer> fractalContainer);
	void SetParametersForPerspectiveProjection(sParamRender *paramRender);
	void SetParametersForShaders(sParamRender *paramRender, sRenderData *renderData);
	void SetParametersForStereoscopic(sRenderData *renderData);
	QMap<QString, int> SetParametersAndDataForTextures(sRenderData *renderData);
	void SetParametersAndDataForMaterials(
		const QMap<QString, int> &textureIndexes, sRenderData *renderData, sParamRender *paramRender);
	void DynamicDataForAOVectors(std::shared_ptr<const sParamRender> paramRender,
		std::shared_ptr<const cNineFractals> fractals, std::shared_ptr<sRenderData> renderData);
	void SetParametersForIterationWeight(cNineFractals *fractals);
	void SetParameters(std::shared_ptr<const cParameterContainer> paramContainer,
		std::shared_ptr<const cFractalContainer> fractalContainer,
		std::shared_ptr<sParamRender> paramRender, std::shared_ptr<cNineFractals> fractals,
		std::shared_ptr<sRenderData> renderData, bool meshExportModeEnable);

	// Monte Carlo / tile processing of cOpenClEngineRenderFractal::RenderMulti (static upstream methods)
	using sConcurentTileProcess = cOpenClEngineRenderFractal::sConcurentTileProcess;
	using sConcurentTileProcessSharedData = cOpenClEngineRenderFractal::sConcurentTileProcessSharedData;
	using sConcurentTileProcessInputData = cOpenClEngineRenderFractal::sConcurentTileProcessInputData;
	static sRGBFloat MCMixColor(const cOpenCLWorkerOutputQueue::sClSingleOutput &output,
		const sRGBFloat &pixel, const sRGBFloat &oldPixel);
	static void PutMultiPixel(quint64 xx, quint64 yy, const sRGBFloat &newPixel,
		unsigned short newAlpha, const sRGB8 &color, float zDepth, unsigned short opacity,
		cImage *image);
	static void PutMultiPixelOptional(quint64 xx, quint64 yy, const sRGBFloat &color,
		const sRGBFloat &normal, const sRGBFloat &specular, const sRGBFloat &world,
		const sRGBFloat &shadows, const sRGBFloat &gi, const sRGBFloat &notDenoised,
		std::shared_ptr<cImage> &image);
	static void MixChannels(const cOpenCLWorkerOutputQueue::sClSingleOutput &output,
		const sClPixel &pixelCl, std::shared_ptr<cImage> image, quint64 xx, quint64 yy,
		const sRGBFloat &pixel, bool useOptionalChannels);
	static void ConcurentProcessTile(sConcurentTileProcess &data);
	static inline sRGBFloat clFloat3TosRGBFloat(const cl_float3 &clPixel)
	{
		return cOpenClEngineRenderFractal::clFloat3TosRGBFloat(clPixel);
	}
	static QList<QPoint> calculateOptimalTileSequence(int gridWidth, int gridHeight);
	static bool sortByCenterDistanceAsc(
		const QPoint &v1, const QPoint &v2, int gridWidth, int gridHeight);

	// members used by the extracted code (same names as the upstream class)
	QString definesCollector;
	std::unique_ptr<sClInConstants> constantInBuffer;
	std::unique_ptr<sClMeshExport> constantInMeshExportBuffer;
	QByteArray inBuffer;
	QByteArray inTextureBuffer;
	std::vector<cl_char> perlinNoiseSeeds;
	const int perlinNoiseArraySize = 512;
	std::unique_ptr<cOpenClDynamicData> dynamicData;
	std::unique_ptr<cOpenClTexturesData> texturesData;
	QStringList listOfUsedFormulas;
	QStringList customFormulaCodes;
	enumClRenderEngineMode renderEngineMode = clRenderEngineTypeFull;
	bool autoRefreshMode = false;
	bool monteCarlo = false;
	bool meshExportMode = false;
	bool distanceMode = false;
	bool useOptionalImageChannels = false;
	double reservedGpuTime = 0;

	// managed-side results
	QByteArray program;
	std::string buildOptions;
};

#include "netrender.hpp"
#include "texture_cache.h"
#include "extracted.inc" // generated by generate.py into <out>/generated

// 原版 nebula 引擎的主機端（cOpenClEngineRenderNebula）：成員與原版同名，方法由 generate.py 逐字抽出
class MhNebulaHost
{
public:
	void SetParameters(std::shared_ptr<const cParameterContainer> paramContainer,
		std::shared_ptr<const cFractalContainer> fractalContainer,
		std::shared_ptr<sParamRender> paramRender, std::shared_ptr<cNineFractals> fractals);
	void CreateListOfHeaderFiles(QStringList &clHeaderFiles);
	void CreateListOfIncludes(const QStringList &clHeaderFiles, const QString &openclPathSlash,
		std::shared_ptr<const cParameterContainer> params, const QString &openclEnginePath,
		QByteArray &programEngine);
	static QString toCamelCase(const QString &s);
	static void AddInclude(QByteArray &program, const QString &filePath) { MhOfficialHost::AddInclude(program, filePath); }

	QString definesCollector;
	QStringList customFormulaCodes;
	QStringList listOfUsedFormulas;
	quint64 numberOfPixels = 0;
	std::unique_ptr<sClInConstants> constantInBuffer;
	QByteArray inBuffer;
	std::unique_ptr<cOpenClDynamicData> dynamicData;
	double zBufferDefault = 0.0;
	QByteArray program;
	std::string buildOptions;
};

#include "extracted_nebula.inc"

struct MhHandle
{
	MhOfficialHost host;
	std::shared_ptr<cParameterContainer> params;
	std::shared_ptr<cFractalContainer> fractals;
	std::shared_ptr<sParamRender> paramRender;
	std::shared_ptr<cNineFractals> nineFractals;
	std::shared_ptr<sRenderData> renderData;
	// ABI 8: copies taken right after cSettings::Decode, before this host's overrides (size, OpenCL mode, camera).
	std::shared_ptr<cParameterContainer> decodedParams;
	std::shared_ptr<cFractalContainer> decodedFractals;
	std::unique_ptr<MhNebulaHost> nebula; // nebula_mode 的場景（cOpenClEngineRenderNebula）
};

static void mh_error(char *message, int capacity, const std::string &text)
{
	if (message && capacity > 0)
	{
		std::strncpy(message, text.c_str(), capacity - 1);
		message[capacity - 1] = 0;
	}
}

// Deterministic output: upstream allocates POD buffers such as sClInConstants with plain
// 'new' and copies structs with padding into byte arrays. Zero-filled allocations (plus
// -ftrivial-auto-var-init=zero for locals, see Makefile) make every handle's outputs
// byte-identical for the same input, which program caching and parity tests rely on.
// -fno-elide-constructors keeps the upstream clCopy*Cl() "target" structs real locals (so the
// zero init covers their padding) instead of being constructed in uninitialized return slots.
void *operator new(std::size_t size)
{
	if (void *p = std::calloc(size ? size : 1, 1)) return p;
	throw std::bad_alloc();
}
void *operator new[](std::size_t size) { return operator new(size); }
void operator delete(void *p) noexcept { std::free(p); }
void operator delete[](void *p) noexcept { std::free(p); }
void operator delete(void *p, std::size_t) noexcept { std::free(p); }
void operator delete[](void *p, std::size_t) noexcept { std::free(p); }

static bool definitionsReady = false;
// Upstream host code keeps global state (systemData, systemDirectories, newFractalList,
// texture cache): preparation is serialized. Handles are independent once created.
static std::mutex createMutex;

#define MH_API extern "C" __declspec(dllexport)

// ABI of the exported functions below; bump on any signature or 'what' change.
MH_API int mh_ok_abi() { return 10; }
// Hash over the upstream commit, compiled upstream files, kernel sources and this adapter.
MH_API const char *mh_ok_contract()
{
	return
#include "contract.inc"
		;
}

// settingsText: content of a .fract file. sharedDir: folder holding opencl/ and formula/
// (with trailing slash). width/height override image_width/image_height.
// camera (ABI 6, may be null): 10 doubles = camera xyz, target xyz, top xyz, vertical FOV in degrees.
// Applied exactly like cRenderJob::ChangeCameraTargetPosition (cCameraTarget::SetCameraTargetTop),
// with three-point perspective and legacy_coordinate_system off so image top follows the top vector.
// ABI 10：flags 位元 0（MH_KEEP_LEGACY_COORDINATES）＝外部相機時保留參數表的 legacy_coordinate_system
// （Capture 出圖與原版 2.34 一致：舊格式檔案的影像上下翻轉）；不設時關掉，讓畫面上方跟著相機（視窗 Preview）。
#define MH_KEEP_LEGACY_COORDINATES 1
static void *mh_create(const char *settingsText, const char *sharedDir, int width, int height,
	const double *camera, int flags, char *error, int capacity);

MH_API void *mh_ok_create(
	const char *settingsText, const char *sharedDir, int width, int height, char *error, int capacity)
{
	return mh_create(settingsText, sharedDir, width, height, nullptr, 0, error, capacity);
}

MH_API void *mh_ok_create_camera(const char *settingsText, const char *sharedDir, int width, int height,
	const double *camera, char *error, int capacity)
{
	return mh_create(settingsText, sharedDir, width, height, camera, 0, error, capacity);
}

MH_API void *mh_ok_create_camera_flags(const char *settingsText, const char *sharedDir, int width, int height,
	const double *camera, int flags, char *error, int capacity)
{
	return mh_create(settingsText, sharedDir, width, height, camera, flags, error, capacity);
}

static void *mh_create(const char *settingsText, const char *sharedDir, int width, int height,
	const double *camera, int flags, char *error, int capacity)
{
	std::lock_guard<std::mutex> lock(createMutex);
	try
	{
		if (!settingsText || !sharedDir) throw std::invalid_argument("缺少設定文字或共用資料夾路徑");
		if (width < 2 || height < 2 || width > 65535 || height > 65535)
			throw std::invalid_argument("影像尺寸必須在 2～65535 之間");
		lastError.clear();
		systemDirectories.sharedDir = QString::fromUtf8(sharedDir);
		if (!definitionsReady)
		{
			// InitSystem (system.cpp): locale and decimal point used by the settings parser
			systemData.locale = QLocale::system();
			systemData.locale.setNumberOptions(QLocale::OmitGroupSeparator);
			QLocale::setDefault(systemData.locale);
			systemData.decimalPoint = QLocale::system().decimalPoint();
			DefineFractalList(&newFractalList);
			// cTexture 讀檔前查 gNetRender->IsClient() 與 gTextureCache（原版程式不改）。Mandelhopper 沒有網路渲染：
			// 給一個不建構的 cNetRender 儲存區，每個 4 位元組都是 2（netRenderDevuceType_UNKNOWN），
			// 所以 deviceType 不是 CLIENT／SERVER；只會被 IsClient()／IsServer() 讀取。貼圖快取用原版的 cTextureCache。
			static_assert(cNetRender::netRenderDevuceType_UNKNOWN == 2, "netrender.hpp enum changed");
			alignas(alignof(cNetRender)) static int inertNetRender[(sizeof(cNetRender) + sizeof(int) - 1) / sizeof(int)];
			for (int &v : inertNetRender) v = int(cNetRender::netRenderDevuceType_UNKNOWN);
			gNetRender = reinterpret_cast<cNetRender *>(inertNetRender);
			if (!gTextureCache) gTextureCache = std::make_shared<cTextureCache>();
			definitionsReady = true;
		}
		auto h = std::make_unique<MhHandle>();
		h->params.reset(new cParameterContainer);
		h->fractals.reset(new cFractalContainer);
		h->params->SetContainerName("main");
		InitParams(h->params);
		for (int i = 0; i < NUMBER_OF_FRACTALS; i++)
		{
			h->fractals->at(i)->SetContainerName(QString("fractal") + QString::number(i));
			InitFractalParams(h->fractals->at(i));
		}
		cSettings settings(cSettings::formatFullText);
		if (!settings.LoadFromString(QString::fromUtf8(settingsText)))
			throw std::runtime_error("無法辨識的設定文字（不是 .fract 格式）");
		if (!settings.Decode(h->params, h->fractals)) throw std::runtime_error("設定文字解析失敗");
		h->decodedParams = std::make_shared<cParameterContainer>(*h->params);
		h->decodedFractals = std::make_shared<cFractalContainer>(*h->fractals);
		// Upstream's <=2.071 primitive-material conversion stores a double into a colour parameter
		// (settings.cpp: Set(transparency_interior_color, Get<double>(...))). In memory the colour stays
		// valid (cMultiVal::Store(double) keeps the RGB type and only touches component 0), but CreateText
		// then writes "65535", which upstream re-reads as hex 0x65535. Re-store every colour through its own
		// type in the snapshot so the text describes the in-memory scene. Rendering parameters are untouched.
		for (const QString &name : h->decodedParams->GetListOfParameters())
			if (h->decodedParams->GetAsOneParameter(name).GetValueType() == parameterContainer::typeRgb)
				h->decodedParams->Set(name, h->decodedParams->Get<sRGB>(name));
		h->params->Set("image_width", width);
		h->params->Set("image_height", height);
		h->params->Set("opencl_enabled", true);
		h->params->Set("opencl_mode", int(MhOfficialHost::clRenderEngineTypeFull));
		if (camera)
		{
			for (int i = 0; i < 10; i++)
				if (!std::isfinite(camera[i])) throw std::invalid_argument("相機參數必須是有限數值");
			if (!(camera[9] > 0.0 && camera[9] < 179.0)) throw std::invalid_argument("視角必須在 0～179 度之間");
			CVector3 eye(camera[0], camera[1], camera[2]), target(camera[3], camera[4], camera[5]),
				top(camera[6], camera[7], camera[8]);
			if (eye == target) throw std::invalid_argument("相機位置與目標點不可相同");
			cCameraTarget cameraTarget(eye, target, top);
			// cRenderJob::ChangeCameraTargetPosition
			h->params->Set("camera", cameraTarget.GetCamera());
			h->params->Set("target", cameraTarget.GetTarget());
			h->params->Set("camera_top", cameraTarget.GetTopVector());
			h->params->Set("camera_rotation", cameraTarget.GetRotation() * 180.0 / M_PI);
			h->params->Set("camera_distance_to_target", cameraTarget.GetDistance());
			// 全景（等距長方／魚眼）：保留參數表的投影類型與視角，只換相機位置與方向（Projection Capture 用）
			int tablePerspective = h->params->Get<int>("perspective_type");
			if (tablePerspective == int(params::perspThreePoint))
			{
				h->params->Set("fov", camera[9]);
				h->params->Set("perspective_type", int(params::perspThreePoint));
			}
			if (!(flags & MH_KEEP_LEGACY_COORDINATES)) h->params->Set("legacy_coordinate_system", false);
		}

		// cRenderJob::PrepareData (no textures loaded from files beyond what materials need)
		h->renderData.reset(new sRenderData);
		if (h->params->Get<bool>("legacy_coordinate_system"))
			h->renderData->imageRegion.Set(-0.5, -0.5, 0.5, 0.5);
		else
			h->renderData->imageRegion.Set(-0.5, 0.5, 0.5, -0.5);
		h->renderData->screenRegion.Set(0, 0, width, height);
		bool loadTextures = true; // 圖片貼圖：受管端先把路徑解析成可讀的檔案（JPEG 等轉成 PNG，OfficialTextureFiles.cs）
		// cRenderJob::LoadTextures（render_job.cpp，逐字；網路渲染分支在原版即已註解）
		{
			int frameNo = 0;
			if (h->params->Get<bool>("textured_background"))
				h->renderData->textures.backgroundTexture = cTexture(h->params->Get<QString>("file_background"), cTexture::doNotUseMipmaps, frameNo, true, false);
			if (h->params->Get<bool>("env_mapping_enable"))
				h->renderData->textures.envmapTexture = cTexture(h->params->Get<QString>("file_envmap"), cTexture::doNotUseMipmaps, frameNo, true, false);
			if (h->params->Get<int>("ambient_occlusion_mode") == params::AOModeMultipleRays
					&& h->params->Get<bool>("ambient_occlusion_enabled"))
				h->renderData->textures.lightmapTexture = cTexture(h->params->Get<QString>("file_lightmap"), cTexture::doNotUseMipmaps, frameNo, true, false);
		}
		CreateMaterialsMap(h->params, &h->renderData->materials, loadTextures, true, false);
		h->renderData->lights.Set(h->params, h->fractals, loadTextures, true, false);
		h->renderData->perlinNoise.reset(
			new cPerlinNoiseOctaves(h->params->Get<int>("clouds_random_seed")));
		h->renderData->objectData.resize(NUMBER_OF_FRACTALS);

		// cRenderJob::Execute
		h->paramRender.reset(new sParamRender(h->params, &h->renderData->objectData));
		h->nineFractals.reset(new cNineFractals(h->fractals, h->params));
		h->renderData->ValidateObjects();

		// cOpenClEngineRenderFractal::SetParameters + LoadSourcesAndCompile (source part)
		auto &host = h->host;
		// 自訂公式（formula 10000）：原版 SetParameters 把程式碼寫到 GetOpenCLTempFolder()/customN.cl，kernel 再 #include。
		// 原版的資料夾是使用者資料夾裡的 .mandelbulber/openclTemp；這裡改成系統暫存區，並以全部 formula_code 的雜湊分資料夾：
		// 編譯（受管端，可能在之後）時檔案內容不會被另一個場景覆寫。原版程式不改，只設定它讀的資料夾（0.3.77-beta.24）。
		{
			QCryptographicHash codeHash(QCryptographicHash::Sha256);
			for (int i = 0; i < NUMBER_OF_FRACTALS; i++) codeHash.addData(h->fractals->at(i)->Get<QString>("formula_code").toUtf8());
			QString hidden = QDir::tempPath() + "/Mandelhopper/custom-formulas/" + QString(codeHash.result().toHex().left(16)) + "/";
			systemDirectories.SetDataDirectoryHidden(hidden);
			if (!QDir().mkpath(systemDirectories.GetOpenCLTempFolder()))
				throw std::runtime_error("無法建立自訂公式暫存資料夾：" + systemDirectories.GetOpenCLTempFolder().toStdString());
		}
		host.customFormulaCodes = QStringList();
		for (int i = 0; i < NUMBER_OF_FRACTALS; i++) host.customFormulaCodes.append(QString());
		host.SetParameters(h->params, h->fractals, h->paramRender, h->nineFractals, h->renderData, false);

		QString openclPath = systemDirectories.sharedDir + "opencl" + QDir::separator();
		QString openclEnginePath = openclPath + "engines" + QDir::separator();
		QStringList clHeaderFiles;
		host.CreateListOfHeaderFiles(clHeaderFiles);
		host.program.append("#define USE_OPENCL 1\n");
		if (h->params->Get<bool>("opencl_precision"))
			host.program.append(QString("#define DOUBLE_PRECISION 1\n").toUtf8());
		host.CreateListOfIncludes(clHeaderFiles, openclPath, h->params, openclEnginePath, host.program);
		host.LoadSourceWithMainEngine(openclEnginePath, host.program);
		// LoadSourceWithMainEngine ends the source with "//<MD4 of custom formula code>" (a cache
		// key only). This static Qt computes hashes through OpenSSL 3, which has no MD4 in its
		// default provider, so the result is uninitialized memory. Replace that last line with a
		// deterministic SHA-256 of the same input.
		{
			int lastLine = host.program.lastIndexOf("\n//");
			if (lastLine >= 0) host.program.truncate(lastLine + 1);
			QCryptographicHash customHash(QCryptographicHash::Sha256);
			for (const QString &code : host.customFormulaCodes) customHash.addData(code.toUtf8());
			host.program.append("//" + customHash.result().toHex());
		}

		// cOpenClEngine::Build options (program hash define omitted: cache key only)
		host.buildOptions = "-w -cl-single-precision-constant -cl-denorms-are-zero -cl-mad-enable";
		if (h->params->Get<bool>("opencl_use_fast_relaxed_math"))
			host.buildOptions += " -cl-fast-relaxed-math";
		host.buildOptions += " -DOPENCL_KERNEL_CODE";
		host.buildOptions += host.definesCollector.toStdString();
		if (h->params->Get<bool>("nebula_mode"))
		{
			// cOpenClEngineRenderNebula::SetParameters + LoadSourcesAndCompile（原始碼部分）
			h->nebula = std::make_unique<MhNebulaHost>();
			auto &nb = *h->nebula;
			for (int i = 0; i < NUMBER_OF_FRACTALS; i++) nb.customFormulaCodes.append(QString());
			nb.SetParameters(h->params, h->fractals, h->paramRender, h->nineFractals);
			QStringList nebulaHeaders;
			nb.CreateListOfHeaderFiles(nebulaHeaders);
			nb.program.append("#define USE_OPENCL 1\n");
			if (h->params->Get<bool>("opencl_precision"))
				nb.program.append(QString("#define DOUBLE_PRECISION 1\n").toUtf8());
			nb.CreateListOfIncludes(nebulaHeaders, openclPath, h->params, openclEnginePath, nb.program);
			nb.program.append(LoadUtf8TextFromFile(openclEnginePath + "nebula.cl"));
			QCryptographicHash nebulaHash(QCryptographicHash::Sha256); // 原版用 MD4（只是快取鍵），同上改成 SHA-256
			for (const QString &code : nb.customFormulaCodes) nebulaHash.addData(code.toUtf8());
			nb.program.append("//" + nebulaHash.result().toHex());
			nb.buildOptions = "-w -cl-single-precision-constant -cl-denorms-are-zero -cl-mad-enable";
			if (h->params->Get<bool>("opencl_use_fast_relaxed_math")) nb.buildOptions += " -cl-fast-relaxed-math";
			nb.buildOptions += " -DOPENCL_KERNEL_CODE";
			nb.buildOptions += nb.definesCollector.toStdString();
		}
		if (!lastError.empty()) throw std::runtime_error(lastError);
		return h.release();
	}
	catch (const std::exception &e)
	{
		mh_error(error, capacity, e.what());
		return nullptr;
	}
	catch (const QString &e)
	{
		mh_error(error, capacity, e.toStdString());
		return nullptr;
	}
	catch (...)
	{
		mh_error(error, capacity, "原生端發生未知例外");
		return nullptr;
	}
}

MH_API void mh_ok_destroy(void *handle)
{
	delete static_cast<MhHandle *>(handle);
}

// 原版 CalculateDistanceMinPlane（calculate_distance.cpp）的同一個演算法。原版函式在迴圈裡呼叫
// gApplication->processEvents() 與停止旗標（這個主機沒有 QApplication），所以照抄迴圈、只拿掉這兩個 UI 步驟。
static double mh_min_plane(std::shared_ptr<const sParamRender> params, std::shared_ptr<const cNineFractals> fractals,
	const CVector3 planePoint, const CVector3 direction, const CVector3 orthDirection)
{
	double distStep = 0.0;
	CVector3 point = planePoint;
	const double detail = 0.5;
	const int transVectorAngles = 5;
	CVector3 rotationAxis = planePoint;
	rotationAxis.Normalize();
	// 原版靠使用者按停止中斷；這裡沒有 UI，加步數與時間上限（無限延伸的碎形會一直小步前進），超過回傳 NaN 當成失敗
	const auto deadline = std::chrono::steady_clock::now() + std::chrono::milliseconds(1500);
	int guard = 0;
	while (distStep == 0 || distStep > 0.00001)
	{
		if (++guard > 20000 || std::chrono::steady_clock::now() > deadline) return std::nan("");
		CVector3 pointNextBest(0, 0, 0);
		double newDistStepMin = 0;
		for (int i = 0; i <= transVectorAngles; i++)
		{
			const double angle = (double(i) / transVectorAngles) * 2.0 * M_PI;
			CVector3 transversalVect = orthDirection;
			transversalVect = transversalVect.RotateAroundVectorByAngle(rotationAxis, angle);
			transversalVect.Normalize();
			CVector3 pointNext = point + direction * distStep;
			if (i > 0) pointNext += transversalVect * distStep / 2.0;
			const sDistanceIn in(pointNext, 0, false);
			sDistanceOut out;
			const double dist = CalculateDistance(*params.get(), *fractals.get(), in, &out);
			const double newDistStep = dist * detail * 0.5;
			if (newDistStep < newDistStepMin || newDistStepMin == 0)
			{
				pointNextBest = pointNext;
				newDistStepMin = newDistStep;
			}
		}
		if (newDistStepMin > 1000) newDistStepMin = 1000;
		if (distStep != 0 && newDistStepMin > distStep) break;
		distStep = newDistStepMin;
		point = pointNextBest;
		if (point.Length() > 1000000) return 0; // 原版：surface not found
	}
	return CVector3(point - planePoint).Dot(direction);
}

// ABI 9：原版「Bounding box as limits」（cInterface::SetBoundingBoxAsLimitsTotal → SetBoundingBoxAsLimits，interface.cpp）
// 的計算部分：從 ±limit_outer_bounding 的六個面往內找碎形表面，回傳 limit_min／limit_max（中心 ± 範圍 × 0.6）。
// out6 = minX minY minZ maxX maxY maxZ。不改 handle 的參數；呼叫端決定是否寫回 limits_enabled。
MH_API int mh_ok_bounding_limits(void *handle, double *out6, char *error, int capacity)
{
	std::lock_guard<std::mutex> lock(createMutex);
	try
	{
		auto *h = static_cast<MhHandle *>(handle);
		if (!h || !out6) throw std::invalid_argument("缺少 handle 或輸出陣列");
		double outerBounding = h->params->Get<double>("limit_outer_bounding");
		CVector3 outerBoundingMin(-outerBounding, -outerBounding, -outerBounding);
		CVector3 outerBoundingMax(outerBounding, outerBounding, outerBounding);
		CVector3 boundingCenter = (outerBoundingMin + outerBoundingMax) / 2;
		auto parTemp = std::make_shared<cParameterContainer>();
		*parTemp = *h->params;
		parTemp->Set("limits_enabled", false);
		parTemp->Set("interior_mode", false);
		std::shared_ptr<sParamRender> params(new sParamRender(parTemp));
		std::shared_ptr<cNineFractals> fractals(new cNineFractals(h->fractals, parTemp));
		CVector3 point;
		point = CVector3(outerBoundingMin.x, boundingCenter.y, boundingCenter.z);
		double minX = point.x + mh_min_plane(params, fractals, point, CVector3(1, 0, 0), CVector3(0, 1, 0));
		point = CVector3(boundingCenter.x, outerBoundingMin.y, boundingCenter.z);
		double minY = point.y + mh_min_plane(params, fractals, point, CVector3(0, 1, 0), CVector3(0, 0, 1));
		point = CVector3(boundingCenter.x, boundingCenter.y, outerBoundingMin.z);
		double minZ = point.z + mh_min_plane(params, fractals, point, CVector3(0, 0, 1), CVector3(1, 0, 0));
		point = CVector3(outerBoundingMax.x, boundingCenter.y, boundingCenter.z);
		double maxX = point.x - mh_min_plane(params, fractals, point, CVector3(-1, 0, 0), CVector3(0, -1, 0));
		point = CVector3(boundingCenter.x, outerBoundingMax.y, boundingCenter.z);
		double maxY = point.y - mh_min_plane(params, fractals, point, CVector3(0, -1, 0), CVector3(0, 0, -1));
		point = CVector3(boundingCenter.x, boundingCenter.y, outerBoundingMax.z);
		double maxZ = point.z - mh_min_plane(params, fractals, point, CVector3(0, 0, -1), CVector3(-1, 0, 0));
		double medX = (maxX + minX) / 2.0, medY = (maxY + minY) / 2.0, medZ = (maxZ + minZ) / 2.0;
		double rangeX = maxX - minX, rangeY = maxY - minY, rangeZ = maxZ - minZ;
		out6[0] = medX - rangeX * 0.6; out6[1] = medY - rangeY * 0.6; out6[2] = medZ - rangeZ * 0.6;
		out6[3] = medX + rangeX * 0.6; out6[4] = medY + rangeY * 0.6; out6[5] = medZ + rangeZ * 0.6;
		for (int i = 0; i < 6; i++)
			if (!std::isfinite(out6[i])) throw std::runtime_error("包圍盒計算結果不是有限數值");
		return 1;
	}
	catch (const std::exception &e)
	{
		mh_error(error, capacity, e.what());
		return 0;
	}
	catch (...)
	{
		mh_error(error, capacity, "原生端發生未知例外");
		return 0;
	}
}

// Program text of an upstream post-processing engine, assembled like its LoadSourcesAndCompile:
// "#define USE_OPENCL 1", AddInclude(header) for each header, then the engine file inline.
// cOpenClEngineRenderSSAO / ...DOFPhase1 / ...DOFPhase2 / ...PostFilter (hdrBlur, chromaticAberration).
static QByteArray mh_post_source(const QStringList &clHeaderFiles, const QString &engineFileName)
{
	QString openclPath = systemDirectories.sharedDir + "opencl" + QDir::separator();
	QString openclEnginePath = openclPath + "engines" + QDir::separator();
	QByteArray programEngine;
	programEngine.append("#define USE_OPENCL 1\n");
	for (int i = 0; i < clHeaderFiles.size(); i++)
		MhOfficialHost::AddInclude(programEngine, openclPath + clHeaderFiles.at(i));
	programEngine.append(LoadUtf8TextFromFile(openclEnginePath + engineFileName));
	return programEngine;
}

// cOpenClEngineRenderDOF::RenderDOF, host part between phase 1 and phase 2: sort the z-buffer
// (cPostRenderingDOF::QuickSortZBuffer) and, for every pass, randomize the order. The loop is
// copied verbatim from opencl_engine_render_dof.cpp (minus progress signals), including its
// OpenMP pragma: upstream builds with OpenMP and the parallel shuffle changes the statistics.
// zBuffer: width*height floats. outZ/outIndex: passes*width*height entries. Returns passes.
MH_API int mh_ok_dof_orders(void *handle, const float *zBuffer, int width, int height, float *outZ, int *outIndex)
{
	auto *h = static_cast<MhHandle *>(handle);
	if (!h || !zBuffer || width < 1 || height < 1) return -1;
	const sParamRender *paramRender = h->paramRender.get();
	int numberOfPasses = paramRender->DOFNumberOfPasses;
	if (!outZ || !outIndex) return numberOfPasses;
	quint64 numberOfPixels = quint64(height) * quint64(width);
	std::vector<cPostRenderingDOF::sSortZ<float>> tempSort(numberOfPixels);
	for (quint64 i = 0; i < numberOfPixels; i++)
	{
		tempSort[i].z = zBuffer[i];
		tempSort[i].i = i;
	}
	cPostRenderingDOF::QuickSortZBuffer(tempSort.data(), 1, numberOfPixels - 1);
	for (int pass = 0; pass < numberOfPasses; pass++)
	{
		float neutral = paramRender->DOFFocus;
		float deep = paramRender->DOFRadius * (width + height) / 2000.0;
// Randomize Z-buffer
#pragma omp parallel for schedule(dynamic, 1)
		for (qint64 i = numberOfPixels - 1; i >= 0; i--)
		{
			cPostRenderingDOF::sSortZ<float> temp;
			temp = tempSort[i];
			float z1 = temp.z;
			float size1 = (z1 - neutral) / z1 * deep;
			qint64 randomStep = i;
			bool done = false;
			qint64 ii;
			do
			{
				ii = i - Random(randomStep);
				if (ii <= 0) ii = 0;
				cPostRenderingDOF::sSortZ<float> temp2 = tempSort[ii];
				float z2 = temp2.z;
				float size2 = (z2 - neutral) / z2 * deep;
				if (size1 * size2 > 0)
				{
					float sizeCompare;
					if (size1 > 0)
					{
						sizeCompare = size2 / size1;
					}
					else
					{
						sizeCompare = size1 / size2;
					}
					int intDiff = int((1.0f - sizeCompare) * 500);
					intDiff *= intDiff;
					if (intDiff < Random(10000))
					{
						done = true;
					}
					else
					{
						done = false;
					}
				}
				else
				{
					done = false;
				}
				randomStep = int(randomStep * 0.7 - 1.0);
				if (randomStep <= 0) done = true;
			} while (!done);
			tempSort[i] = tempSort[ii];
			tempSort[ii] = temp;
		}
		for (quint64 i = 0; i < numberOfPixels; i++)
		{
			outZ[pass * numberOfPixels + i] = tempSort[i].z;
			outIndex[pass * numberOfPixels + i] = int(tempSort[i].i);
		}
	}
	return numberOfPasses;
}

// what: 0 program source, 1 build options, 2 constant buffer (sClInConstants),
// 3 dynamic data (inBuff), 4 texture data, 5 Perlin seeds, 6 image width/height (2 ints),
// 7 sizeof(sClPixel), 8 image adjustments (5 floats), 9 scene summary text,
// 10 sampling setup (11 floats), 11 post-processing settings (22 floats),
// 12..16 post engine program text: SSAO, DOF phase 1, DOF phase 2, HDR blur, chromatic
// aberration. ABI 2 added 10; ABI 3 added 11..16 and mh_ok_dof_orders; ABI 4 added post[21].
// 17 effective parameters as upstream full settings text (ABI 7); 18 the same before host overrides (ABI 8).
// Returns the full length; copies min(length, capacity) bytes when buffer is non-null.
MH_API int mh_ok_get(void *handle, int what, void *buffer, int capacity)
{
	auto *h = static_cast<MhHandle *>(handle);
	if (!h) return -1;
	auto &host = h->host;
	const char *data = nullptr;
	int length = 0;
	int dims[2];
	static thread_local std::string diagnostics;
	switch (what)
	{
		case 18:
		{
			// ABI 8: the document as upstream decoded it (all parameters, defaults included), before host overrides.
			cSettings settings(cSettings::formatFullText);
			settings.BeQuiet(true);
			settings.CreateText(h->decodedParams, h->decodedFractals);
			diagnostics = settings.GetSettingsText().toStdString();
			data = diagnostics.c_str();
			length = int(diagnostics.size());
			break;
		}
		case 17:
		{
			// ABI 7: every parameter after upstream decode and this host's overrides, in the upstream
			// full-text format (cSettings::CreateText, formatFullText). Used by the Writer round trip to
			// compare effective parameters independent of file version, key aliases and default spelling.
			cSettings settings(cSettings::formatFullText);
			settings.BeQuiet(true);
			settings.CreateText(h->params, h->fractals);
			diagnostics = settings.GetSettingsText().toStdString();
			data = diagnostics.c_str();
			length = int(diagnostics.size());
			break;
		}
		case 9:
		{
			const auto &p = *h->paramRender;
			const auto &c = host.constantInBuffer->params;
			diagnostics = QString("camera %1 %2 %3 target %4 %5 %6 | N %7 DEFactor %8 detail %9 | cl camera %10 %11 %12 cl N %13 imageWidth %14 | formula0 %15 formula1 %16 hybrid %17")
				.arg(p.camera.x).arg(p.camera.y).arg(p.camera.z)
				.arg(p.target.x).arg(p.target.y).arg(p.target.z)
				.arg(p.N).arg(p.DEFactor).arg(p.detailLevel)
				.arg(c.camera.s[0]).arg(c.camera.s[1]).arg(c.camera.s[2]).arg(c.N).arg(c.imageWidth)
				.arg(int(h->nineFractals->GetFractal(0)->formula)).arg(int(h->nineFractals->GetFractal(1)->formula))
				.arg(h->nineFractals->IsHybrid())
				.toStdString();
			diagnostics += QString(" | fov %1 viewAngle %2 %3 %4 top %5 %6 %7 perspective %8")
				.arg(p.fov).arg(p.viewAngle.x).arg(p.viewAngle.y).arg(p.viewAngle.z)
				.arg(p.topVector.x).arg(p.topVector.y).arg(p.topVector.z).arg(int(p.perspectiveType))
				.toStdString();
			data = diagnostics.c_str();
			length = int(diagnostics.size());
			break;
		}
		case 0:
			data = host.program.constData();
			length = host.program.size();
			break;
		case 1:
			data = host.buildOptions.c_str();
			length = int(host.buildOptions.size());
			break;
		case 2:
			data = reinterpret_cast<const char *>(host.constantInBuffer.get());
			length = sizeof(sClInConstants);
			break;
		case 3:
			data = host.inBuffer.constData();
			length = host.inBuffer.size();
			break;
		case 4:
			data = host.inTextureBuffer.constData();
			length = host.inTextureBuffer.size();
			break;
		case 5:
			data = reinterpret_cast<const char *>(host.perlinNoiseSeeds.data());
			length = int(host.perlinNoiseSeeds.size());
			break;
		case 6:
			dims[0] = h->paramRender->imageWidth;
			dims[1] = h->paramRender->imageHeight;
			data = reinterpret_cast<const char *>(dims);
			length = sizeof(dims);
			break;
		case 7:
			dims[0] = sizeof(sClPixel);
			dims[1] = 0;
			data = reinterpret_cast<const char *>(dims);
			length = sizeof(int);
			break;
		case 8:
		{
			// cImage::CalculatePixel inputs: brightness, contrast, gamma, saturation, hdr
			static thread_local float adj[5];
			const auto &a = h->paramRender->imageAdjustments;
			adj[0] = a.brightness;
			adj[1] = a.contrast;
			adj[2] = a.imageGamma;
			adj[3] = a.saturation;
			adj[4] = a.hdrEnabled ? 1.0f : 0.0f;
			data = reinterpret_cast<const char *>(adj);
			length = sizeof(adj);
			break;
		}
		case 10:
		{
			// Sampling setup read by cOpenClEngineRenderFractal::RenderMulti (11 ints/floats):
			// monteCarlo, DOFSamples, DOFMinSamples, DOFMaxNoise, monteCarloGIRadianceLimit,
			// monteCarloPixelLevelOptimization, monteCarloDenoiserEnable, monteCarloDenoiserStrength,
			// antialiasingEnabled, antialiasingOclDepth, antialiasingAdaptive.
			static thread_local float sampling[11];
			const auto &p = host.constantInBuffer->params;
			sampling[0] = host.monteCarlo ? 1.0f : 0.0f;
			sampling[1] = float(p.DOFSamples);
			sampling[2] = float(p.DOFMinSamples);
			sampling[3] = p.DOFMaxNoise;
			sampling[4] = p.monteCarloGIRadianceLimit;
			sampling[5] = float(p.monteCarloPixelLevelOptimization);
			sampling[6] = float(p.monteCarloDenoiserEnable);
			sampling[7] = float(p.monteCarloDenoiserStrength);
			sampling[8] = float(p.antialiasingEnabled);
			sampling[9] = float(p.antialiasingOclDepth);
			sampling[10] = float(p.antialiasingAdaptive);
			data = reinterpret_cast<const char *>(sampling);
			length = sizeof(sampling);
			break;
		}
		case 11:
		{
			// Inputs of cRenderJob::RenderSSAOWithOpenCl / RenderDOFWithOpenCl /
			// RenderPostFiltersWithOpenCl and the engines' SetParameters (full engine mode):
			// 0 SSAO on, 1 fov, 2 SSAO quality (q*q, min 3), 3 SSAO random mode, 4 AO intensity,
			// 5..7 AO colour, 8 DOF on (non-MC), 9 DOF radius, 10 DOF focus, 11 DOF passes,
			// 12 DOF blur opacity, 13 DOF max radius, 14 HDR blur on, 15 HDR blur radius,
			// 16 HDR blur intensity, 17 chromatic aberration on, 18 radius, 19 intensity, 20 reverse,
			// 21 opencl_job_size_multiplier (DOF phase 2 chunking).
			static thread_local float post[22];
			const sParamRender *p = h->paramRender.get();
			int quality = p->ambientOcclusionQuality * p->ambientOcclusionQuality;
			if (quality < 3) quality = 3;
			post[0] = p->ambientOcclusionEnabled && p->ambientOcclusionMode == params::AOModeScreenSpace ? 1.0f : 0.0f;
			post[1] = float(p->fov);
			post[2] = float(quality);
			post[3] = p->SSAO_random_mode ? 1.0f : 0.0f;
			post[4] = p->ambientOcclusion;
			post[5] = p->ambientOcclusionColor.R;
			post[6] = p->ambientOcclusionColor.G;
			post[7] = p->ambientOcclusionColor.B;
			post[8] = p->DOFEnabled && !p->DOFMonteCarlo ? 1.0f : 0.0f;
			post[9] = float(p->DOFRadius);
			post[10] = float(p->DOFFocus);
			post[11] = float(p->DOFNumberOfPasses);
			post[12] = float(p->DOFBlurOpacity);
			post[13] = float(p->DOFMaxRadius);
			post[14] = p->hdrBlurEnabled ? 1.0f : 0.0f;
			post[15] = float(p->hdrBlurRadius);
			post[16] = float(p->hdrBlurIntensity);
			post[17] = p->postChromaticAberrationEnabled ? 1.0f : 0.0f;
			post[18] = p->postChromaticAberrationRadius;
			post[19] = p->postChromaticAberrationIntensity;
			post[20] = p->postChromaticAberrationReverse ? 1.0f : 0.0f;
			post[21] = float(h->params->Get<int>("opencl_job_size_multiplier")); // cOpenClEngine::InitOptimalJob
			data = reinterpret_cast<const char *>(post);
			length = sizeof(post);
			break;
		}
		case 12:
		case 13:
		case 14:
		case 15:
		case 16:
		{
			static thread_local QByteArray postSource;
			switch (what)
			{
				case 12: postSource = mh_post_source({"opencl_typedefs.h", "ssao_cl.h", "opencl_algebra.h"}, "ssao.cl"); break;
				case 13: postSource = mh_post_source({"opencl_typedefs.h", "dof_cl.h"}, "dof_phase1.cl"); break;
				case 14: postSource = mh_post_source({"opencl_typedefs.h", "dof_cl.h"}, "dof_phase2.cl"); break;
				case 15: postSource = mh_post_source({"opencl_typedefs.h", "hdr_blur_cl.h", "opencl_algebra.h"}, "hdr_blur.cl"); break;
				default: postSource = mh_post_source({"opencl_typedefs.h", "chromatic_aberration_cl.h", "opencl_algebra.h"}, "chromatic_aberration.cl"); break;
			}
			data = postSource.constData();
			length = postSource.size();
			break;
		}
		case 24: // 背景貼圖（PrepareBufferForBackground）：int 寬、int 高，接著寬×高個 float4（RGB、1）
		{
			static thread_local std::vector<float> background;
			const auto &tex = h->renderData->textures.backgroundTexture;
			quint64 texWidth = tex.Width(), texHeight = tex.Height();
			background.assign(2 + texWidth * texHeight * 4, 0.0f);
			reinterpret_cast<int *>(background.data())[0] = int(texWidth);
			reinterpret_cast<int *>(background.data())[1] = int(texHeight);
			for (quint64 y = 0; y < texHeight; y++)
				for (quint64 x = 0; x < texWidth; x++)
				{
					sRGBFloat pixel = tex.FastPixel(x, y);
					float *o = background.data() + 2 + (x + y * texWidth) * 4;
					o[0] = pixel.R; o[1] = pixel.G; o[2] = pixel.B; o[3] = 1.0f;
				}
			data = reinterpret_cast<const char *>(background.data());
			length = int(background.size() * sizeof(float));
			break;
		}
		case 19: // nebula 程式原始碼（不是 nebula 場景時長度 0）
		case 20: // nebula 編譯參數
		case 21: // nebula 常數緩衝（sClInConstants）
		case 22: // nebula 動態資料（漸層）
		case 23: // nebula 資訊：double[6] = 像素數、zBufferDefault、nebula_brightness、每像素樣本數、N、constant brightness
		{
			static thread_local std::string nebulaText;
			static thread_local double nebulaInfo[6];
			if (!h->nebula) { data = ""; length = 0; break; }
			auto &nb = *h->nebula;
			switch (what)
			{
				case 19: data = nb.program.constData(); length = nb.program.size(); break;
				case 20: nebulaText = nb.buildOptions; data = nebulaText.c_str(); length = int(nebulaText.size()); break;
				case 21: data = reinterpret_cast<const char *>(nb.constantInBuffer.get()); length = sizeof(sClInConstants); break;
				case 22: data = nb.inBuffer.constData(); length = nb.inBuffer.size(); break;
				default:
					nebulaInfo[0] = double(nb.numberOfPixels);
					nebulaInfo[1] = nb.zBufferDefault;
					nebulaInfo[2] = nb.constantInBuffer->params.nebulaBrighness;
					nebulaInfo[3] = nb.constantInBuffer->params.nebulaNumberOfSamplesPerPixel;
					nebulaInfo[4] = nb.constantInBuffer->params.N;
					nebulaInfo[5] = nb.constantInBuffer->params.nebulaConstantBrighness ? 1.0 : 0.0;
					data = reinterpret_cast<const char *>(nebulaInfo); length = sizeof(nebulaInfo); break;
			}
			break;
		}
		default: return -1;
	}
	if (buffer && capacity > 0) std::memcpy(buffer, data, std::min(length, capacity));
	return length;
}

// ============================================================================================
// Monte Carlo / tile session: the host side of cOpenClEngineRenderFractal::RenderMulti and
// cOpenClWorkerThread::ProcessRenderingLoop, with the kernel launches done by managed code.
// Per tile the managed side asks for the next tile (upstream scheduler), builds the pixel
// sequence (UpdatePixelSequence), launches fractal3D and hands the sClPixel output back; the
// upstream ConcurentProcessTile then mixes samples, estimates noise, masks pixels and runs the
// denoiser on the upstream cImage, as in Mandelbulber.
// ============================================================================================
struct MhMcSession
{
	MhHandle *h = nullptr;
	std::shared_ptr<cImage> image;
	std::shared_ptr<cDenoiser> denoiser;
	QList<QPoint> tileSequence;
	std::shared_ptr<cOpenClScheduler> scheduler;
	MhOfficialHost::sConcurentTileProcessSharedData tileSharedData;
	MhOfficialHost::sConcurentTileProcessInputData tileInputData;
	cOpenClEngine::sOptimalJob optimalJob;
	std::vector<bool> pixelMask;
	int maxWorkgroupSize = 0;
	int numberOfSamples = 1;
	quint64 gridWidth = 0, gridHeight = 0;
};

// stepSizeX/stepSizeY: cOpenClEngine::InitOptimalJob tile size for fractal3D; maxWorkgroupSize:
// device CL_DEVICE_MAX_WORK_GROUP_SIZE (worker sub-tiles); maxSamples > 0 caps DOF_samples.
// info[4] receives: numberOfSamples, grid columns, grid rows, number of tiles.
MH_API void *mh_ok_mc_begin(void *handle, int stepSizeX, int stepSizeY, int maxWorkgroupSize,
	int maxSamples, int *info, char *error, int capacity)
{
	try
	{
		auto *h = static_cast<MhHandle *>(handle);
		if (!h || stepSizeX < 1 || stepSizeY < 1 || maxWorkgroupSize < 1 || !info)
			throw std::invalid_argument("Monte Carlo 工作階段參數無效");
		auto &host = h->host;
		const sParamRenderCl &params = host.constantInBuffer->params;
		auto s = std::make_unique<MhMcSession>();
		s->h = h;
		s->maxWorkgroupSize = maxWorkgroupSize;
		quint64 width = params.imageWidth;
		quint64 height = params.imageHeight;

		// cRenderJob::InitImage: optional channels as configured, normalWorld always (denoiser)
		sImageOptional imageOptional;
		imageOptional.optionalNormal = h->params->Get<bool>("normal_enabled");
		imageOptional.optionalNormalWorld = true;
		imageOptional.optionalSpecular = h->params->Get<bool>("specular_enabled");
		imageOptional.optionalWorld = true; // Mandelhopper needs world positions for Rhino
		imageOptional.optionalDiffuse = h->params->Get<bool>("diffuse_enabled");
		imageOptional.optionalShadows = h->params->Get<bool>("shadow_channel_enabled");
		imageOptional.optionalGlobalIlluination = h->params->Get<bool>("gi_channel_enabled");
		imageOptional.optionalNotDenoised = h->params->Get<bool>("not_denoised_channel_enabled");
		s->image = std::make_shared<cImage>(int(width), int(height), true);
		if (!s->image->ChangeSize(width, height, imageOptional)) throw std::runtime_error("影像緩衝配置失敗");

		// ---- RenderMulti setup (opencl_engine_render_fractal.cpp), same order and formulas
		bool monteCarlo = host.monteCarlo;
		int numberOfSamples = 1;
		int minNumberOfSamples = params.DOFMinSamples;
		float noiseTarget = params.DOFMaxNoise;
		if (monteCarlo)
		{
			numberOfSamples = params.DOFSamples;
		}
		bool useAntiAliasing = params.antialiasingEnabled
													 && host.renderEngineMode == MhOfficialHost::clRenderEngineTypeFull
													 && !params.DOFMonteCarlo;
		// 原版抗鋸齒（RenderMulti）：取樣數表、可適應時的雜訊目標；子像素偏移由受管端依 AddAntiAliasingParameters 設定
		QVector<int> aaSampleNumberTable;
		if (useAntiAliasing)
		{
			aaSampleNumberTable.append(5);
			aaSampleNumberTable.append(9);
			aaSampleNumberTable.append(45);
			aaSampleNumberTable.append(81);
			aaSampleNumberTable.append(405);
			aaSampleNumberTable.append(729);
			numberOfSamples = aaSampleNumberTable.at(params.antialiasingOclDepth);
			if (params.antialiasingAdaptive)
			{
				minNumberOfSamples = 0;
				noiseTarget = 100.0 / numberOfSamples;
			}
			else
			{
				minNumberOfSamples = numberOfSamples;
			}
		}
		bool useDenoiser = monteCarlo && params.monteCarloDenoiserEnable && !useAntiAliasing
											 && host.renderEngineMode == MhOfficialHost::clRenderEngineTypeFull;
		if (maxSamples > 0 && numberOfSamples > maxSamples) numberOfSamples = maxSamples;

		s->optimalJob.stepSizeX = stepSizeX;
		s->optimalJob.stepSizeY = stepSizeY;
		s->optimalJob.stepSize = quint64(stepSizeX) * stepSizeY;
		s->gridWidth = width / s->optimalJob.stepSizeX;
		s->gridHeight = height / s->optimalJob.stepSizeY;
		s->tileSequence = MhOfficialHost::calculateOptimalTileSequence(s->gridWidth + 1, s->gridHeight + 1);
		s->scheduler.reset(new cOpenClScheduler(&s->tileSequence));
		s->denoiser.reset(new cDenoiser(
			int(width), int(height), cDenoiser::enumStrength(params.monteCarloDenoiserStrength)));
		if (monteCarlo)
		{
			s->tileSharedData.pixelNoiseBuffer.resize(width * height);
			s->pixelMask.resize(width * height);
			s->tileSharedData.donePixelsMask.resize(width * height);
			std::fill(s->pixelMask.begin(), s->pixelMask.end(), true);
			std::fill(s->tileSharedData.pixelNoiseBuffer.begin(), s->tileSharedData.pixelNoiseBuffer.end(), 0.0);
		}
		bool pixelLevelOptimization = params.monteCarloPixelLevelOptimization || useAntiAliasing;
		const quint64 noiseTableSize = (s->gridWidth + 1) * (s->gridHeight + 1);
		s->tileSharedData.noiseTable.resize(noiseTableSize);
		for (quint64 i = 0; i < noiseTableSize; i++) s->tileSharedData.noiseTable[i] = 0.0;
		s->tileSharedData.firstBlurcalculated = false;
		if (useDenoiser) s->denoiser->AllocMem();
		s->tileSharedData.pixelsRendered = 0;
		s->tileSharedData.lastMonteCarloLoop = 1;
		s->tileSharedData.maskedPixelsCounter = 0;
		s->tileSharedData.doneMC = 0.0;
		s->tileSharedData.doneMCpixels = 0;
		s->tileSharedData.tilesRenderedCounter = 0;
		double noiseFilterFactor = std::min(1.0 / sqrt(numberOfSamples), 0.5);
		auto &in = s->tileInputData;
		in.useAntiAliasing = useAntiAliasing;
		in.pixelLevelOptimization = pixelLevelOptimization;
		in.useDenoiser = useDenoiser;
		in.monteCarlo = monteCarlo;
		in.useOptionalImageChannels = host.useOptionalImageChannels;
		in.minNumberOfSamples = minNumberOfSamples;
		in.outputIndex = 0;
		in.noiseTarget = noiseTarget;
		in.noiseFilterFactor = noiseFilterFactor;
		in.width = width;
		in.height = height;
		in.gridWidth = s->gridWidth;
		in.gridHeight = s->gridHeight;
		in.numberOfPixels = width * height;
		in.aaSampleNumberTable = aaSampleNumberTable;
		in.optimalJob = &s->optimalJob;
		s->numberOfSamples = numberOfSamples;

		info[0] = numberOfSamples;
		info[1] = int(s->gridWidth + 1);
		info[2] = int(s->gridHeight + 1);
		info[3] = s->tileSequence.size();
		return s.release();
	}
	catch (const std::exception &e)
	{
		mh_error(error, capacity, e.what());
		return nullptr;
	}
}

MH_API void mh_ok_mc_end(void *session) { delete static_cast<MhMcSession *>(session); }

// Scheduler calls of cOpenClWorkerThread::ProcessRenderingLoop.
MH_API void mh_ok_mc_reserve(void *session, int tile, int monteCarloLoop)
{
	static_cast<MhMcSession *>(session)->scheduler->ReserveTile(tile, monteCarloLoop);
}
MH_API int mh_ok_mc_all_done(void *session, int monteCarloLoop)
{
	return static_cast<MhMcSession *>(session)->scheduler->AllDone(monteCarloLoop) ? 1 : 0;
}
MH_API int mh_ok_mc_next_tile(void *session, int lastTile, int monteCarloLoop)
{
	return static_cast<MhMcSession *>(session)->scheduler->GetNextTileToRender(lastTile, monteCarloLoop);
}
MH_API int mh_ok_mc_tile_enabled(void *session, int tile)
{
	return static_cast<MhMcSession *>(session)->scheduler->IsTileEnabled(tile) ? 1 : 0;
}

// Job rectangle of a tile (ProcessRenderingLoop): out[6] = jobX, jobY, jobWidth, jobHeight, gridX, gridY.
MH_API int mh_ok_mc_tile(void *session, int tile, int *out)
{
	auto *s = static_cast<MhMcSession *>(session);
	quint64 gridX = s->scheduler->getTileSequence()->at(tile).x();
	quint64 gridY = s->scheduler->getTileSequence()->at(tile).y();
	quint64 jobX = gridX * s->optimalJob.stepSizeX;
	quint64 jobY = gridY * s->optimalJob.stepSizeY;
	quint64 imageWidth = s->tileInputData.width, imageHeight = s->tileInputData.height;
	if (jobX >= imageWidth || jobY >= imageHeight) return 0;
	quint64 pixelsLeftX = imageWidth - jobX;
	quint64 pixelsLeftY = imageHeight - jobY;
	out[0] = int(jobX);
	out[1] = int(jobY);
	out[2] = int(std::min(s->optimalJob.stepSizeX, pixelsLeftX));
	out[3] = int(std::min(s->optimalJob.stepSizeY, pixelsLeftY));
	out[4] = int(gridX);
	out[5] = int(gridY);
	return 1;
}

// cOpenClWorkerThread::UpdatePixelSequence, sequence part verbatim (opencl_worker_thread.cpp).
MH_API int mh_ok_mc_sequence(void *session, int jobX, int jobY, int jobWidth, int jobHeight, int *out)
{
	auto *s = static_cast<MhMcSession *>(session);
	std::vector<int> inPixelSequenceBuffer(quint64(jobWidth) * jobHeight);
	const std::vector<bool> *pixelMask = &s->pixelMask;
	qint64 imageWidth = s->tileInputData.width;
	quint64 sequenceSize = 0;
	int subTileSize = sqrt(s->maxWorkgroupSize);
	if (pixelMask->size() > 0)
	{
		quint64 sequenceIndex = 0;
		for (quint64 y = 0; y < quint64(jobHeight); y += subTileSize)
		{
			for (quint64 x = 0; x < quint64(jobWidth); x += subTileSize)
			{
				bool havePixel = false;
				for (quint64 yy = y; yy < std::min(y + subTileSize, quint64(jobHeight)); yy++)
				{
					for (quint64 xx = x; xx < std::min(x + subTileSize, quint64(jobWidth)); xx++)
					{
						if (pixelMask->at((xx + jobX) + (yy + jobY) * imageWidth))
						{
							havePixel = true;
							break;
						}
					}
					if (havePixel) break;
				}
				for (quint64 yy = y; yy < std::min(y + subTileSize, quint64(jobHeight)); yy++)
				{
					for (quint64 xx = x; xx < std::min(x + subTileSize, quint64(jobWidth)); xx++)
					{
						if (havePixel)
						{
							inPixelSequenceBuffer[sequenceIndex] = xx + yy * jobWidth;
							sequenceIndex++;
						}
					}
				}
			}
		}
		sequenceSize = sequenceIndex;
	}
	else
	{
		quint64 sequenceIndex = 0;
		for (quint64 y = 0; y < quint64(jobHeight); y += subTileSize)
		{
			for (quint64 x = 0; x < quint64(jobWidth); x += subTileSize)
			{
				for (quint64 yy = y; yy < std::min(y + subTileSize, quint64(jobHeight)); yy++)
				{
					for (quint64 xx = x; xx < std::min(x + subTileSize, quint64(jobWidth)); xx++)
					{
						inPixelSequenceBuffer[sequenceIndex] = xx + yy * jobWidth;
						sequenceIndex++;
					}
				}
			}
		}
		sequenceSize = sequenceIndex;
	}
	if (sequenceSize == 0)
	{
		sequenceSize = 1;
		inPixelSequenceBuffer[0] = 0;
	}
	std::memcpy(out, inPixelSequenceBuffer.data(), sequenceSize * sizeof(int));
	return int(sequenceSize);
}

// One finished tile: the RenderMulti collection loop + ConcurentProcessTile.
// pixels: jobWidth*jobHeight sClPixel as written by fractal3D; sequence: the launched sequence.
MH_API int mh_ok_mc_process(void *session, int tile, int monteCarloLoop, int aaDepth, const int *job,
	const void *pixels, const int *sequence, int sequenceSize)
{
	auto *s = static_cast<MhMcSession *>(session);
	cOpenCLWorkerOutputQueue::sClSingleOutput output;
	output.jobX = job[0];
	output.jobY = job[1];
	output.jobWidth = job[2];
	output.jobHeight = job[3];
	output.gridX = job[4];
	output.gridY = job[5];
	output.tileIndex = tile;
	output.monteCarloLoop = monteCarloLoop;
	output.aaDepth = aaDepth;
	quint64 length = quint64(job[2]) * quint64(job[3]);
	cOpenCLWorkerOutputQueue::sClDataBuffer dataBuffer(sizeof(sClPixel), length);
	const char *start = static_cast<const char *>(pixels);
	dataBuffer.data.assign(start, start + length * sizeof(sClPixel));
	output.outputBuffers.append(dataBuffer);
	output.pixelSequence.assign(sequence, sequence + sequenceSize);
	output.sequenceSize = sequenceSize;
	if (!s->scheduler->IsTileEnabled(tile)) return 0;
	MhOfficialHost::sConcurentTileProcess itemToProcess;
	itemToProcess.tile = output;
	itemToProcess.inOut = &s->tileSharedData;
	itemToProcess.in = &s->tileInputData;
	itemToProcess.image = s->image;
	itemToProcess.scheduler = s->scheduler;
	itemToProcess.denoiser = s->denoiser;
	itemToProcess.renderData = s->h->renderData.get();
	itemToProcess.params = &s->h->host.constantInBuffer->params;
	itemToProcess.pixelMask = &s->pixelMask;
	MhOfficialHost::ConcurentProcessTile(itemToProcess);
	return 1;
}

// FinallRefreshOfImage: post image = image (NullPostEffect).
MH_API void mh_ok_mc_finish(void *session) { static_cast<MhMcSession *>(session)->image->NullPostEffect(); }

// Pixel planes of the session cImage, width*height each: 0 image RGB (3 floats), 1 post image RGB,
// 2 zBuffer (float), 3 alpha (ushort), 4 colour (3 bytes), 5 opacity (ushort), 6 world (3 floats),
// 7 pixel mask (byte). Returns the bytes required.
MH_API long long mh_ok_mc_read(void *session, int what, void *out, long long capacity)
{
	auto *s = static_cast<MhMcSession *>(session);
	auto &image = *s->image;
	quint64 width = s->tileInputData.width, height = s->tileInputData.height, n = width * height;
	const long long sizes[] = {12, 12, 4, 2, 3, 2, 12, 1};
	if (what < 0 || what > 7) return -1;
	long long bytes = sizes[what] * (long long)n;
	if (!out || capacity < bytes) return bytes;
	auto *f = static_cast<float *>(out);
	auto *u = static_cast<quint16 *>(out);
	auto *b = static_cast<quint8 *>(out);
	for (quint64 y = 0; y < height; y++)
		for (quint64 x = 0; x < width; x++)
		{
			quint64 i = x + y * width;
			switch (what)
			{
				case 0: { const sRGBFloat &p = image.GetPixelImage(x, y); f[i * 3] = p.R; f[i * 3 + 1] = p.G; f[i * 3 + 2] = p.B; break; }
				case 1: { const sRGBFloat &p = image.GetPixelPostImage(x, y); f[i * 3] = p.R; f[i * 3 + 1] = p.G; f[i * 3 + 2] = p.B; break; }
				case 2: f[i] = image.GetPixelZBuffer(x, y); break;
				case 3: u[i] = image.GetPixelAlpha(x, y); break;
				case 4: { const sRGB8 &c = image.GetPixelColor(x, y); b[i * 3] = c.R; b[i * 3 + 1] = c.G; b[i * 3 + 2] = c.B; break; }
				case 5: u[i] = image.GetPixelOpacity(x, y); break;
				case 6: { sRGBFloat p = image.GetPixelWorld(x, y); f[i * 3] = p.R; f[i * 3 + 1] = p.G; f[i * 3 + 2] = p.B; break; }
				case 7: b[i] = s->pixelMask.empty() ? 1 : (s->pixelMask[i] ? 1 : 0); break;
			}
		}
	return bytes;
}
