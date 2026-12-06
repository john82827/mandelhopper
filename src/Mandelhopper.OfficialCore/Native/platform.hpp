// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#ifndef _USE_MATH_DEFINES
#define _USE_MATH_DEFINES
#endif
// Headless host services only. Formula/vector/matrix/parameter preprocessing
// mathematics are compiled from the pinned upstream sources, not reproduced here.
#include <algorithm>
#include <array>
#include <cmath>
#include <cstring>
#include <memory>
#include <stdexcept>
#include <string>
#include <unordered_map>
#include <vector>
#include <iostream>
class QString : public std::string {
public:
 using std::string::string;
 QString(const std::string &s):std::string(s){}
 static QString number(double v){return std::to_string(v);}
 template<class... T> QString arg(const T&...)const{return *this;}
};
inline QString operator+(const QString&a,const QString&b){return QString(static_cast<const std::string&>(a)+static_cast<const std::string&>(b));}
inline QString operator+(const QString&a,const char*b){return QString(static_cast<const std::string&>(a)+b);}
struct QDir {static QString separator(){return "/";}};
struct MhDirectories {QString sharedDir;};
inline MhDirectories systemDirectories;
inline auto& qCritical(){return std::cerr;}
inline void qFatal(const char*message){throw std::invalid_argument(message);}
inline bool qIsNull(double value){return value==0.0;}
inline void WriteLog(const QString&,int){}
#define Q_UNUSED(value) (void)(value)
#define MANDELBULBER2_SRC_SYSTEM_DIRECTORIES_HPP_
#define MANDELBULBER2_SRC_PARAMETERS_HPP_
#define MANDELBULBER2_SRC_WRITE_LOG_HPP_
#include "src/algebra.hpp"
struct MhParameter {const char*key;double value[4];};
class cParameterContainer {
 std::unordered_map<std::string,std::array<double,4>> values;
public:
 cParameterContainer(const MhParameter*input,int count){for(int i=0;i<count;i++){
  if(!input[i].key)throw std::invalid_argument("Null parameter key");
  std::array<double,4> value;std::copy(input[i].value,input[i].value+4,value.begin());
  if(!values.emplace(input[i].key,value).second)throw std::invalid_argument("Duplicate parameter: "+std::string(input[i].key));
 }}
 template<class T>T Get(const char*key)const{
  auto found=values.find(key);if(found==values.end())throw std::invalid_argument("Missing official parameter: "+std::string(key));
  auto&v=found->second;
  if constexpr(std::is_same_v<T,CVector3>)return CVector3(v[0],v[1],v[2]);
  else if constexpr(std::is_same_v<T,CVector4>)return CVector4(v[0],v[1],v[2],v[3]);
  else return static_cast<T>(v[0]);
 }
 template<class T>T Get(const char*key,int index)const{return Get<T>((std::string(key)+"_"+std::to_string(index)).c_str());}
};
