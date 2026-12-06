// SPDX-License-Identifier: GPL-3.0-or-later
// Empty implementations for upstream subsystems that the host preparation path links
// against but never executes: GUI main window/log, error dialogs, animation frames,
// keyframes, network rendering, HTTP resource download, image file saving and the CPU
// image buffer. Every function here is unreachable for a single still-frame OpenCL
// setup; the ones that could be reached report a failure instead of doing work.
#include <memory>
#include <stdexcept>
#include <QString>
#include <QStringList>

#include "animation_frames.hpp"
#include "cimage.hpp"
#include "error_message.hpp"
#include "file_image.hpp"
#include "keyframes.hpp"
#include "netrender.hpp"
#include "resource_http_provider.hpp"

class cInterface;
class RenderWindow
{
public:
	void AppendToLog(const QString &text);
};
void RenderWindow::AppendToLog(const QString &) {}

cInterface *gMainInterface = nullptr;
cErrorMessage *gErrorMessage = nullptr;
cNetRender *gNetRender = nullptr;
class QApplication;
QApplication *gApplication = nullptr; // referenced only inside the disabled net-render branch

void cErrorMessage::showMessage(QString, enumMessageType, QWidget *) {}
void cErrorMessage::showMessageFromOtherThread(QString, enumMessageType, QWidget *) {}

[[noreturn]] static void mh_unreachable(const char *what)
{
	throw std::runtime_error(std::string("原生主機不支援：") + what);
}

void cAnimationFrames::AddFrame(
	const std::shared_ptr<cParameterContainer>, const std::shared_ptr<cFractalContainer>, int, int)
{
	mh_unreachable("animation frames");
}
void cAnimationFrames::ModifyFrame(int, sAnimationFrame &) { mh_unreachable("animation frames"); }
cAnimationFrames::sAnimationFrame cAnimationFrames::GetFrame(int) const
{
	mh_unreachable("animation frames");
}
int cAnimationFrames::GetNumberOfFrames() const { return 0; }
void cAnimationFrames::ClearAll() {}
std::shared_ptr<cParameterContainer> cAnimationFrames::ContainerSelector(
	QString, std::shared_ptr<cParameterContainer>, std::shared_ptr<cFractalContainer>)
{
	mh_unreachable("animation frames");
}
void cAnimationFrames::RemoveAllAudioParameters(std::shared_ptr<cParameterContainer>) {}
void cAnimationFrames::LoadAllAudioFiles(std::shared_ptr<cParameterContainer>) {}
void cKeyframes::ChangeMorphType(int, parameterContainer::enumMorphType)
{
	mh_unreachable("keyframes");
}

QString cNetRender::GetFileFromNetRender(QString, int) { mh_unreachable("network rendering"); }

cResourceHttpProvider::cResourceHttpProvider(QString &name) : filename(name) {}
bool cResourceHttpProvider::IsUrl()
{
	return filename.startsWith("http://") || filename.startsWith("https://");
}
QString cResourceHttpProvider::cacheAndGetFilename() { mh_unreachable("HTTP resources"); }
void cResourceHttpProvider::moreData() {}
void cResourceHttpProvider::closeFile() {}

QStringList ImageFileSave::ImageChannelNames() { return QStringList(); }
QString ImageFileSave::ImageNameWithoutExtension(QString path) { return path; }
std::shared_ptr<ImageFileSave> ImageFileSave::create(QString, enumImageFileType,
	std::shared_ptr<cImage>, QMap<enumImageContentType, structSaveImageChannel>)
{
	mh_unreachable("image saving");
}


// ---- QtWidgets entry points referenced only by upstream GUI helpers (system.cpp UI style,
// font and palette setup; primitives.cpp combo-box filling). Those helpers never run in the
// host, so QtWidgets is not linked; these definitions only satisfy the linker.
#include <QApplication>
#include <QComboBox>
#include <QStyleFactory>

QFont QApplication::font() { mh_unreachable("QtWidgets"); }
void QApplication::setFont(const QFont &, const char *) { mh_unreachable("QtWidgets"); }
void QApplication::setPalette(const QPalette &, const char *) { mh_unreachable("QtWidgets"); }
void QApplication::setStyle(QStyle *) { mh_unreachable("QtWidgets"); }
void QComboBox::clear() { mh_unreachable("QtWidgets"); }
int QComboBox::count() const { mh_unreachable("QtWidgets"); }
void QComboBox::insertItem(int, const QIcon &, const QString &, const QVariant &) { mh_unreachable("QtWidgets"); }
QStyle *QStyleFactory::create(const QString &) { mh_unreachable("QtWidgets"); }
QStringList QStyleFactory::keys() { mh_unreachable("QtWidgets"); }


// ---- cProgressText (progress strings of cPostRenderingDOF::Render); progress_text.cpp pulls
// in the main window and headless UI slots, so it is not linked.
#include "progress_text.hpp"
cProgressText::cProgressText() {}
void cProgressText::ResetTimer() {}
QString cProgressText::getText(double) { return QString(); }
