# SPDX-License-Identifier: GPL-3.0-or-later
# Native official-kernel host: pinned upstream Mandelbulber 2.34 host C++ (unchanged) plus
# the adapter in this folder, linked statically with Qt 6 into one DLL.
# Driven by tools/Build-OfficialKernel.ps1 (sets PATH, creates folders, runs generate.py).
# Paths are relative and contain no spaces (GNU make cannot handle spaces in targets).
VENDOR ?= ../../vendor/mandelbulber2/mandelbulber2
QT ?= C:/msys64/ucrt64/qt6-static
OUT ?= ../../artifacts/official-kernel
OBJ := $(OUT)/obj
DLL ?= $(OUT)/Mandelhopper.OfficialKernel.Native.dll
MOC := $(QT)/share/qt6/bin/moc.exe
CXX := g++

CXXFLAGS := -std=gnu++17 -O2 -ffunction-sections -fdata-sections -ftrivial-auto-var-init=zero -fno-elide-constructors -fopenmp -DUSE_OPENCL -DQT_STATIC -D_USE_MATH_DEFINES -DCL_TARGET_OPENCL_VERSION=120 \
	-I. -I$(OUT)/generated -I$(VENDOR)/src -I$(VENDOR) -I$(VENDOR)/third-party \
	-I$(QT)/include/qt6 -I$(QT)/include/qt6/QtCore -I$(QT)/include/qt6/QtGui \
	-I$(QT)/include/qt6/QtConcurrent -I$(QT)/include/qt6/QtWidgets -I$(QT)/include/qt6/QtNetwork

# QtWidgets is not linked (see stubs.cpp); set QT_WIDGETS=$(QT)/lib/libQt6Widgets.a to link it.
QT_WIDGETS ?=
LIBS := $(QT_WIDGETS) $(QT)/lib/libQt6Gui.a $(QT)/lib/libQt6Core.a \
	C:/msys64/ucrt64/lib/libOpenCL.dll.a -lgsl -lgslcblas -lpng16 -lharfbuzz -lfreetype -lbz2 \
	-lbrotlidec -lbrotlicommon -lglib-2.0 -lintl -lgraphite2 -lpcre2-8 -lpcre2-16 -lb2 -lz -lssl -lcrypto \
	-ld3d11 -ld3d12 -ldxgi -ldxguid -ldwrite -ld2d1 -luxtheme -lusp10 -lrpcrt4 -lshlwapi -ldwmapi -limm32 \
	-loleaut32 -lsetupapi -lwtsapi32 -lcomdlg32 -lsynchronization -lmpr -luserenv -ladvapi32 -lauthz \
	-lkernel32 -lnetapi32 -lntdll -lole32 -lruntimeobject -lshell32 -luser32 -luuid -lversion -lwinmm \
	-lws2_32 -lcrypt32 -lgdi32 -lbcrypt -latomic -liconv

UNITS := $(filter-out #%,$(file < units.txt))
MOCS := $(filter-out #%,$(file < moc.txt))
obj_of = $(OBJ)/$(subst /,_,$(1)).o
UNIT_OBJS := $(foreach u,$(UNITS),$(call obj_of,$(u)))
MOC_OBJS := $(foreach h,$(MOCS),$(OBJ)/moc_$(basename $(notdir $(h))).o)
LOCAL_OBJS := $(OBJ)/host.o $(OBJ)/stubs.o

all: $(DLL)

define unit_rule
$(call obj_of,$(1)): $(VENDOR)/$(1)
	$(CXX) $(CXXFLAGS) -c $$< -o $$@
endef
$(foreach u,$(UNITS),$(eval $(call unit_rule,$(u))))

define moc_rule
$(OBJ)/moc_$(basename $(notdir $(1))).cpp: $(VENDOR)/$(1)
	$(MOC) $$< -o $$@
$(OBJ)/moc_$(basename $(notdir $(1))).o: $(OBJ)/moc_$(basename $(notdir $(1))).cpp
	$(CXX) $(CXXFLAGS) -c $$< -o $$@
endef
$(foreach h,$(MOCS),$(eval $(call moc_rule,$(h))))

$(OBJ)/host.o: host.cpp $(OUT)/generated/extracted.inc $(OUT)/generated/extracted_nebula.inc $(OUT)/generated/contract.inc
	$(CXX) $(CXXFLAGS) -c $< -o $@
$(OBJ)/stubs.o: stubs.cpp
	$(CXX) $(CXXFLAGS) -c $< -o $@

# ~530 objects exceed the Windows command-line limit: link through a response file.
$(DLL): $(UNIT_OBJS) $(MOC_OBJS) $(LOCAL_OBJS)
	$(file >$(OUT)/objects.rsp,$^)
	$(CXX) -shared -static -s -fopenmp -Wl,--gc-sections -o $@ @$(OUT)/objects.rsp $(LIBS)

.PHONY: all
