// Prenos z D435 pro mereni ruseni GPS (gpsusb.sh). Preklad na robotu:
//   g++ -O1 rsstream.cpp -o /tmp/rsstream -lrealsense2 -L/usr/local/lib -Wl,-rpath,/usr/local/lib
// rsstream <sekund> <sn/s> = hloubka + barva 640x480 ze vsech D435; rsstream reset = jedna kamera z USB 2 zpet na USB 3.
#include <librealsense2/rs.hpp>
#include <iostream>
#include <unistd.h>
#include <vector>
#include <chrono>
int main(int c,char**v){if(c==2){rs2::context r;for(auto&&d:r.query_devices())if(std::string(d.get_info(RS2_CAMERA_INFO_USB_TYPE_DESCRIPTOR))[0]=='2'){d.hardware_reset();break;}_exit(0);}int s=atoi(v[1]),fps=atoi(v[2]);rs2::context x;std::vector<rs2::pipeline> p;std::vector<int> n;
 for(auto&&d:x.query_devices()){rs2::config g;g.enable_device(d.get_info(RS2_CAMERA_INFO_SERIAL_NUMBER));
  std::cout<<d.get_info(RS2_CAMERA_INFO_SERIAL_NUMBER)<<" USB "<<d.get_info(RS2_CAMERA_INFO_USB_TYPE_DESCRIPTOR)<<std::endl;
  g.enable_stream(RS2_STREAM_DEPTH,640,480,RS2_FORMAT_Z16,fps);g.enable_stream(RS2_STREAM_COLOR,640,480,RS2_FORMAT_YUYV,fps);
  try{rs2::pipeline q(x);std::cout<<"start"<<std::endl;q.start(g);p.push_back(q);n.push_back(0);}catch(std::exception&e){std::cout<<"CHYBA "<<e.what()<<std::endl;}}
 auto t=std::chrono::steady_clock::now();
 while(std::chrono::steady_clock::now()-t<std::chrono::seconds(s))for(size_t i=0;i<p.size();i++){rs2::frameset f;if(p[i].try_wait_for_frames(&f,300))n[i]++;}
 for(size_t i=0;i<p.size();i++){std::cout<<"kamera "<<i<<" snimku/s "<<n[i]/double(s)<<std::endl;p[i].stop();}}
